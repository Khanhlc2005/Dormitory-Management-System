using Dorm.Application.Common;
using Dorm.Application.Modules.Housing._Temp;
using Dorm.Application.Modules.Housing.Dtos;
using Dorm.Infrastructure.Modules.Housing.Entities;
using Dorm.Infrastructure.Persistence;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;

namespace Dorm.Application.Modules.Housing.Services;

public interface IRoomService
{
    Task<PagedResult<RoomDto>> ListAsync(RoomListQuery query, CancellationToken ct = default);
    Task<RoomDto> GetAsync(int id, CancellationToken ct = default);
    Task<RoomDto> CreateAsync(CreateRoomRequest request, CancellationToken ct = default);
    Task<RoomDto> UpdateAsync(int id, UpdateRoomRequest request, CancellationToken ct = default);
    Task DeleteAsync(int id, CancellationToken ct = default);
}

public class RoomService(
    AppDbContext db,
    TimeProvider clock,
    IValidator<RoomListQuery> listValidator,
    IValidator<CreateRoomRequest> createValidator,
    IValidator<UpdateRoomRequest> updateValidator) : IRoomService
{
    /// <summary>Phong cua moi hop dong de tinh cho o: (phong, khoang ngay).</summary>
    private sealed record Stay(int RoomId, DateOnly Start, DateOnly End);

    public async Task<PagedResult<RoomDto>> ListAsync(RoomListQuery query, CancellationToken ct = default)
    {
        await listValidator.ValidateAndThrowAsync(query, ct);

        var q = db.Rooms.AsNoTracking();
        if (query.BuildingId is { } buildingId) q = q.Where(r => r.BuildingId == buildingId);
        q = q.ByActivity(query.IsActive, query.Status, r => r.IsActive, r => !r.IsActive);
        var search = query.Search?.Trim();
        if (!string.IsNullOrEmpty(search))
        {
            var pattern = HousingDb.ContainsPattern(search);
            q = q.Where(r => EF.Functions.ILike(r.RoomNumber, pattern, HousingDb.LikeEscapeCharacter)
                || EF.Functions.ILike(r.Building.Code, pattern, HousingDb.LikeEscapeCharacter));
        }

        // isAvailable(from, to) can so hop dong theo ngay nen tinh trong bo nho tren cac phong da loc; so phong nho.
        IReadOnlyDictionary<int, bool>? available = null;
        if (query.From is { } from && query.To is { } to)
        {
            available = await AvailabilityAsync(q, from, to, ct);
            if (query.Available == true)
            {
                var ids = available.Where(a => a.Value).Select(a => a.Key).ToList();
                q = q.Where(r => ids.Contains(r.Id));
            }
        }

        var desc = HousingDb.IsDesc(query);
        q = query.Sort?.ToLowerInvariant() switch
        {
            "building" => q.SortBy(r => r.Building.Code, desc),
            "floor" => q.SortBy(r => r.Floor, desc),
            "capacity" => q.SortBy(r => r.Capacity, desc),
            "monthlyrentperperson" => q.SortBy(r => r.MonthlyRentPerPerson, desc),
            _ => q.SortBy(r => r.RoomNumber, desc),
        };

        var total = await q.CountAsync(ct);
        var rooms = await q.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).Select(Row).ToListAsync(ct);
        var occupants = await OccupantsAsync(rooms.Select(r => r.Id).ToList(), ct);
        var items = rooms.Select(r => ToDto(r, occupants.GetValueOrDefault(r.Id), available?.GetValueOrDefault(r.Id))).ToList();
        return new PagedResult<RoomDto>(items, query.Page, query.PageSize, total);
    }

    /// <summary>BR-06: so hop dong phu hom nay, khong luu. IsOccupied = het cho (D-99).</summary>
    public async Task<RoomDto> GetAsync(int id, CancellationToken ct = default) => await GetDtoAsync(id, ct);

    public async Task<RoomDto> CreateAsync(CreateRoomRequest request, CancellationToken ct = default)
    {
        await createValidator.ValidateAndThrowAsync(request, ct);
        var building = await db.Buildings.AsNoTracking().Where(b => b.Id == request.BuildingId)
            .Select(b => new { b.Code, b.IsActive }).FirstOrDefaultAsync(ct)
            ?? throw new ValidationException([new ValidationFailure(nameof(request.BuildingId), $"Building {request.BuildingId} does not exist.")]);
        if (!building.IsActive)
            throw HousingException.Rule("BR-05", $"Cannot create a room in deactivated building '{building.Code}'.");

        var number = request.RoomNumber.Trim();
        await EnsureUniqueNumberAsync(request.BuildingId, number, null, ct);

        // D-103: phong moi tu co Bed = Capacity (Available), cung transaction voi viec tao phong.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var room = new Room
        {
            BuildingId = request.BuildingId, RoomNumber = number, Floor = request.Floor,
            Capacity = request.Capacity, MonthlyRentPerPerson = request.MonthlyRentPerPerson, IsActive = true,
        };
        db.Rooms.Add(room);
        await db.SaveOrConflictAsync(DuplicateMessage(number), ct);
        await BedRule.EnsureAsync(db, room.Id, room.Capacity, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetDtoAsync(room.Id, ct);
    }

    public async Task<RoomDto> UpdateAsync(int id, UpdateRoomRequest request, CancellationToken ct = default)
    {
        await updateValidator.ValidateAndThrowAsync(request, ct);

        // BR-14 (D-99): khoa dong Room de tao hop dong va giam Capacity khong chay cung luc.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.LockRoomAsync(id, ct);
        var room = await db.Rooms.FirstOrDefaultAsync(r => r.Id == id, ct) ?? throw NotFound(id);

        var number = request.RoomNumber.Trim();
        await EnsureUniqueNumberAsync(room.BuildingId, number, id, ct);

        // BR-02: khong giam Capacity duoi so hop dong chong nhau nhieu nhat tu hom nay.
        if (request.Capacity < room.Capacity)
        {
            var today = HousingTime.Today(clock);
            var stays = await db.Contracts.Where(c => c.RoomId == id).Where(ContractOverlap.NotEnded(today))
                .Select(c => new { c.StartDate, c.EndDate }).ToListAsync(ct);
            var peak = ContractOverlap.MaxConcurrentFrom(stays.Select(s => (s.StartDate, s.EndDate)), today);
            if (request.Capacity < peak)
                throw HousingException.Rule("BR-02",
                    $"Cannot lower Capacity to {request.Capacity}: up to {peak} contracts overlap from today onward.");
        }

        // BR-05 kiem ca o PUT, khong chi DELETE.
        if (room.IsActive && !request.IsActive) await EnsureNoActiveContractsAsync(id, ct);

        room.RoomNumber = number;
        room.Floor = request.Floor;
        room.Capacity = request.Capacity;
        room.MonthlyRentPerPerson = request.MonthlyRentPerPerson;
        room.IsActive = request.IsActive;
        await db.SaveOrConflictAsync(DuplicateMessage(number), ct);
        // D-103: tang Capacity thi bu Bed cho du; giam Capacity khong xoa Bed.
        await BedRule.EnsureAsync(db, id, room.Capacity, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetDtoAsync(id, ct);
    }

    /// <summary>
    /// D-101: xoa cung khi phong chua tung duoc dung (khong hop dong, hoa don, chi so, yeu cau bao tri: moi khoa ngoai
    /// toi Room); nguoc lai 409 BR-05 va huong dan chuyen sang Inactive. Khong tu chuyen Inactive. Noi that di theo phong.
    /// </summary>
    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        // Khoa dong Room: hop dong dang duoc tao (cung giu khoa nay, BR-14) xong truoc, khi do khoa ngoai chan xoa.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.LockRoomAsync(id, ct);
        var number = await db.Rooms.AsNoTracking().Where(r => r.Id == id).Select(r => r.RoomNumber).FirstOrDefaultAsync(ct)
            ?? throw NotFound(id);
        // ExecuteDelete: xoa thang trong DB, khong de EF doan quan he tren cac thuc the dang theo doi.
        try { await db.Rooms.Where(r => r.Id == id).ExecuteDeleteAsync(ct); }
        catch (Exception ex) when (HousingDb.IsForeignKeyViolation(ex))
        {
            throw HousingException.Rule("BR-05",
                $"Room {number} has contracts, invoices, readings or repair requests, so it cannot be deleted. " +
                "Set it to Inactive instead.");
        }
        await tx.CommitAsync(ct);
    }

    private async Task EnsureNoActiveContractsAsync(int roomId, CancellationToken ct)
    {
        var today = HousingTime.Today(clock);
        if (await db.Contracts.Where(ContractOverlap.NotEnded(today)).AnyAsync(c => c.RoomId == roomId, ct))
            throw HousingException.Rule("BR-05", "Cannot deactivate a room while a contract has an EndDate on or after today.");
    }

    private async Task EnsureUniqueNumberAsync(int buildingId, string number, int? exceptId, CancellationToken ct)
    {
        if (await db.Rooms.AnyAsync(r => r.BuildingId == buildingId && r.RoomNumber == number && r.Id != exceptId, ct))
            throw HousingException.Conflict(DuplicateMessage(number));
    }

    /// <summary>isAvailable cua tung phong da loc: phong va toa dang hoat dong, con cho o moi ngay cua [from, to].</summary>
    private async Task<IReadOnlyDictionary<int, bool>> AvailabilityAsync(
        IQueryable<Room> rooms, DateOnly from, DateOnly to, CancellationToken ct)
    {
        var info = await rooms.Select(r => new { r.Id, r.Capacity, Usable = r.IsActive && r.Building.IsActive }).ToListAsync(ct);
        var ids = info.Select(r => r.Id).ToList();
        var stays = (await db.Contracts.AsNoTracking().Where(c => ids.Contains(c.RoomId)).Where(ContractOverlap.Overlapping(from, to))
                .Select(c => new Stay(c.RoomId, c.StartDate, c.EndDate)).ToListAsync(ct))
            .ToLookup(s => s.RoomId);
        return info.ToDictionary(r => r.Id, r => r.Usable
            && ContractOverlap.HasRoom(stays[r.Id].Select(s => (s.Start, s.End)), from, to, r.Capacity));
    }

    private async Task<Dictionary<int, int>> OccupantsAsync(List<int> roomIds, CancellationToken ct)
    {
        var today = HousingTime.Today(clock);
        return await db.Contracts.Where(ContractOverlap.CoveringDay(today)).Where(c => roomIds.Contains(c.RoomId))
            .GroupBy(c => c.RoomId).Select(g => new { RoomId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.RoomId, g => g.Count, ct);
    }

    private async Task<RoomDto> GetDtoAsync(int id, CancellationToken ct)
    {
        var row = await db.Rooms.AsNoTracking().Where(r => r.Id == id).Select(Row).FirstOrDefaultAsync(ct) ?? throw NotFound(id);
        var occupants = await OccupantsAsync([id], ct);
        return ToDto(row, occupants.GetValueOrDefault(id), null);
    }

    private static string DuplicateMessage(string number) => $"Room '{number}' already exists in this building.";

    private static HousingException NotFound(int id) => HousingException.NotFound($"Room {id} was not found.");

    private sealed record RoomRow(int Id, int BuildingId, string BuildingCode, string RoomNumber, int Floor,
        int Capacity, decimal MonthlyRentPerPerson, bool IsActive);

    private static readonly System.Linq.Expressions.Expression<Func<Room, RoomRow>> Row = r =>
        new RoomRow(r.Id, r.BuildingId, r.Building.Code, r.RoomNumber, r.Floor, r.Capacity, r.MonthlyRentPerPerson, r.IsActive);

    private static RoomDto ToDto(RoomRow r, int occupants, bool? isAvailable) =>
        new(r.Id, r.BuildingId, r.BuildingCode, r.RoomNumber, r.Floor, r.Capacity, r.MonthlyRentPerPerson, r.IsActive,
            occupants, occupants >= r.Capacity, isAvailable);
}
