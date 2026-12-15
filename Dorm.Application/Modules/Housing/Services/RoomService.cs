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
    Task<RoomDetailDto> GetAsync(int id, CancellationToken ct = default);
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
    public async Task<PagedResult<RoomDto>> ListAsync(RoomListQuery query, CancellationToken ct = default)
    {
        await listValidator.ValidateAndThrowAsync(query, ct);

        var q = db.Rooms.AsNoTracking();
        if (query.BuildingId is { } buildingId) q = q.Where(r => r.BuildingId == buildingId);
        if (query.IsActive is { } isActive) q = q.Where(r => r.IsActive == isActive);
        var search = query.Search?.Trim();
        if (!string.IsNullOrEmpty(search))
        {
            var pattern = HousingDb.ContainsPattern(search);
            q = q.Where(r => EF.Functions.ILike(r.RoomNumber, pattern, HousingDb.LikeEscapeCharacter)
                || EF.Functions.ILike(r.Building.Code, pattern, HousingDb.LikeEscapeCharacter));
        }

        var desc = HousingDb.IsDesc(query);
        q = query.Sort?.ToLowerInvariant() switch
        {
            "building" => q.SortBy(r => r.Building.Code, desc),
            "floor" => q.SortBy(r => r.Floor, desc),
            "capacity" => q.SortBy(r => r.Capacity, desc),
            "monthlyrentperbed" => q.SortBy(r => r.MonthlyRentPerBed, desc),
            _ => q.SortBy(r => r.RoomNumber, desc),
        };
        return await q.ToPagedAsync(query, ToDto, ct);
    }

    /// <summary>Kem danh sach giuong va isOccupied tai hom nay (BR-06: tinh tu Contract, khong luu).</summary>
    public async Task<RoomDetailDto> GetAsync(int id, CancellationToken ct = default)
    {
        var room = await db.Rooms.AsNoTracking().Include(r => r.Building).Include(r => r.Beds)
            .FirstOrDefaultAsync(r => r.Id == id, ct) ?? throw NotFound(id);

        var today = HousingTime.Today(clock);
        var occupied = await db.Contracts.Where(ContractOverlap.CoveringDay(today))
            .Where(c => c.Bed.RoomId == id).Select(c => c.BedId).Distinct().ToListAsync(ct);

        var beds = room.Beds.OrderBy(b => b.BedCode)
            .Select(b => new BedDto(b.Id, b.RoomId, b.BedCode, b.Status.ToString(), occupied.Contains(b.Id), null))
            .ToList();
        return new RoomDetailDto(room.Id, room.BuildingId, room.Building.Code, room.RoomNumber, room.Floor,
            room.Capacity, room.MonthlyRentPerBed, room.IsActive, beds);
    }

    public async Task<RoomDto> CreateAsync(CreateRoomRequest request, CancellationToken ct = default)
    {
        await createValidator.ValidateAndThrowAsync(request, ct);
        var building = await db.Buildings.AsNoTracking().Where(b => b.Id == request.BuildingId)
            .Select(b => new { b.Code, b.IsActive }).FirstOrDefaultAsync(ct)
            ?? throw new ValidationException([new ValidationFailure(nameof(request.BuildingId), $"Toa nha {request.BuildingId} khong ton tai.")]);
        if (!building.IsActive)
            throw HousingException.Rule("BR-05", $"Cannot create a room in deactivated building '{building.Code}'.");

        var number = request.RoomNumber.Trim();
        await EnsureUniqueNumberAsync(request.BuildingId, number, null, ct);

        var room = new Room
        {
            BuildingId = request.BuildingId, RoomNumber = number, Floor = request.Floor,
            Capacity = request.Capacity, MonthlyRentPerBed = request.MonthlyRentPerBed, IsActive = true,
        };
        db.Rooms.Add(room);
        await db.SaveOrConflictAsync(DuplicateMessage(number), ct);
        return await GetDtoAsync(room.Id, ct);
    }

    public async Task<RoomDto> UpdateAsync(int id, UpdateRoomRequest request, CancellationToken ct = default)
    {
        await updateValidator.ValidateAndThrowAsync(request, ct);

        // Khoa dong Room: tranh vua giam Capacity vua them giuong cung luc (BR-01/BR-02).
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.LockRoomAsync(id, ct);
        var room = await db.Rooms.FirstOrDefaultAsync(r => r.Id == id, ct) ?? throw NotFound(id);

        var number = request.RoomNumber.Trim();
        await EnsureUniqueNumberAsync(room.BuildingId, number, id, ct);

        var bedCount = await db.Beds.CountAsync(b => b.RoomId == id, ct);
        if (request.Capacity < bedCount)
            throw HousingException.Rule("BR-02", $"Khong giam Capacity xuong {request.Capacity} khi phong dang co {bedCount} giuong.");

        // BR-05 kiem ca o PUT, khong chi DELETE.
        if (room.IsActive && !request.IsActive) await EnsureNoActiveContractsAsync(id, ct);

        room.RoomNumber = number;
        room.Floor = request.Floor;
        room.Capacity = request.Capacity;
        room.MonthlyRentPerBed = request.MonthlyRentPerBed;
        room.IsActive = request.IsActive;
        await db.SaveOrConflictAsync(DuplicateMessage(number), ct);
        await tx.CommitAsync(ct);
        return await GetDtoAsync(id, ct);
    }

    /// <summary>D-05: chua co giuong -> xoa cung; da co giuong -> vo hieu hoa (tuan BR-05).</summary>
    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        var room = await db.Rooms.FirstOrDefaultAsync(r => r.Id == id, ct) ?? throw NotFound(id);

        if (!await db.Beds.AnyAsync(b => b.RoomId == id, ct))
        {
            await db.HardDeleteOrDeactivateAsync(room, r => r.IsActive = false, ct);
            return;
        }
        if (!room.IsActive) return;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.LockRoomAsync(id, ct);
        await EnsureNoActiveContractsAsync(id, ct);
        room.IsActive = false;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    private async Task EnsureNoActiveContractsAsync(int roomId, CancellationToken ct)
    {
        var today = HousingTime.Today(clock);
        if (await db.Contracts.Where(ContractOverlap.NotEnded(today)).AnyAsync(c => c.Bed.RoomId == roomId, ct))
            throw HousingException.Rule("BR-05", "Khong the vo hieu hoa phong khi con hop dong Active co EndDate >= hom nay.");
    }

    private async Task EnsureUniqueNumberAsync(int buildingId, string number, int? exceptId, CancellationToken ct)
    {
        if (await db.Rooms.AnyAsync(r => r.BuildingId == buildingId && r.RoomNumber == number && r.Id != exceptId, ct))
            throw HousingException.Conflict(DuplicateMessage(number));
    }

    private async Task<RoomDto> GetDtoAsync(int id, CancellationToken ct) =>
        await db.Rooms.AsNoTracking().Where(r => r.Id == id).Select(ToDto).FirstAsync(ct);

    private static string DuplicateMessage(string number) => $"Phong '{number}' da ton tai trong toa nay.";

    private static HousingException NotFound(int id) => HousingException.NotFound($"Khong tim thay phong {id}.");

    private static readonly System.Linq.Expressions.Expression<Func<Room, RoomDto>> ToDto = r =>
        new RoomDto(r.Id, r.BuildingId, r.Building.Code, r.RoomNumber, r.Floor,
            r.Capacity, r.MonthlyRentPerBed, r.IsActive, r.Beds.Count);
}
