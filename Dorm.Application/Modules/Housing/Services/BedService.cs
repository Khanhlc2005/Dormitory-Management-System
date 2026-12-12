using Dorm.Application.Modules.Housing._Temp;
using Dorm.Application.Modules.Housing.Dtos;
using Dorm.Application.Modules.Housing.Validators;
using Dorm.Infrastructure.Modules.Housing.Entities;
using Dorm.Infrastructure.Persistence;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Dorm.Application.Modules.Housing.Services;

public interface IBedService
{
    Task<IReadOnlyList<BedDto>> ListAsync(int roomId, BedListQuery query, CancellationToken ct = default);
    Task<BedDto> CreateAsync(int roomId, CreateBedRequest request, CancellationToken ct = default);
    Task<BedDto> UpdateAsync(int id, UpdateBedRequest request, CancellationToken ct = default);
    Task DeleteAsync(int id, CancellationToken ct = default);
}

public class BedService(
    AppDbContext db,
    TimeProvider clock,
    IValidator<BedListQuery> listValidator,
    IValidator<CreateBedRequest> createValidator,
    IValidator<UpdateBedRequest> updateValidator) : IBedService
{
    /// <summary>
    /// isOccupied tai hom nay (BR-06). Neu co from/to: isAvailable = phong va toa dang hoat dong, giuong khong
    /// Maintenance va khong co hop dong Active trung [from, to] (BR-11, D-07).
    /// </summary>
    public async Task<IReadOnlyList<BedDto>> ListAsync(int roomId, BedListQuery query, CancellationToken ct = default)
    {
        await listValidator.ValidateAndThrowAsync(query, ct);
        var room = await db.Rooms.AsNoTracking().Where(r => r.Id == roomId)
            .Select(r => new { Usable = r.IsActive && r.Building.IsActive })
            .FirstOrDefaultAsync(ct) ?? throw RoomNotFound(roomId);

        var beds = await db.Beds.AsNoTracking().Where(b => b.RoomId == roomId).OrderBy(b => b.BedCode).ToListAsync(ct);
        var roomContracts = db.Contracts.Where(c => c.Bed.RoomId == roomId);

        var today = HousingTime.Today(clock);
        var occupied = await roomContracts.Where(ContractOverlap.ActiveOn(today)).Select(c => c.BedId).Distinct().ToListAsync(ct);

        HashSet<int>? busyInRange = null;
        if (query.From is { } from && query.To is { } to)
            busyInRange = (await roomContracts.Where(ContractOverlap.ActiveOverlapping(from, to))
                .Select(c => c.BedId).Distinct().ToListAsync(ct)).ToHashSet();

        return beds.Select(b => new BedDto(b.Id, b.RoomId, b.BedCode, b.Status.ToString(),
                occupied.Contains(b.Id),
                busyInRange is null ? null : room.Usable && b.Status != BedStatus.Maintenance && !busyInRange.Contains(b.Id)))
            .ToList();
    }

    public async Task<BedDto> CreateAsync(int roomId, CreateBedRequest request, CancellationToken ct = default)
    {
        await createValidator.ValidateAndThrowAsync(request, ct);

        // Khoa dong Room de hai request them giuong cung luc khong vuot Capacity.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.LockRoomAsync(roomId, ct);
        var room = await db.Rooms.FirstOrDefaultAsync(r => r.Id == roomId, ct) ?? throw RoomNotFound(roomId);

        var bedCount = await db.Beds.CountAsync(b => b.RoomId == roomId, ct);
        if (bedCount >= room.Capacity)
            throw HousingException.Rule("BR-01", $"Phong {room.RoomNumber} da du {room.Capacity} giuong (Capacity), khong them duoc.");

        var code = request.BedCode.Trim();
        await EnsureUniqueCodeAsync(roomId, code, null, ct);

        var bed = new Bed { RoomId = roomId, BedCode = code, Status = BedStatus.Available };
        db.Beds.Add(bed);
        await db.SaveOrConflictAsync(DuplicateMessage(code), ct);
        await tx.CommitAsync(ct);
        return new BedDto(bed.Id, roomId, bed.BedCode, bed.Status.ToString(), false, null);
    }

    public async Task<BedDto> UpdateAsync(int id, UpdateBedRequest request, CancellationToken ct = default)
    {
        await updateValidator.ValidateAndThrowAsync(request, ct);

        // Khoa dong Bed: Phase 06 tao hop dong cung khoa dong nay (BR-14), tranh vua gan vua chuyen Maintenance.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.LockBedAsync(id, ct);
        var bed = await db.Beds.FirstOrDefaultAsync(b => b.Id == id, ct) ?? throw NotFound(id);

        var code = request.BedCode.Trim();
        await EnsureUniqueCodeAsync(bed.RoomId, code, id, ct);

        var today = HousingTime.Today(clock);
        var status = BedStatusNames.Parse(request.Status);
        if (status == BedStatus.Maintenance && bed.Status != BedStatus.Maintenance
            && await db.Contracts.Where(ContractOverlap.ActiveNotEnded(today)).AnyAsync(c => c.BedId == id, ct))
            throw HousingException.Rule("BR-04", "Cannot set a bed to Maintenance while it has a current or upcoming Active contract.");

        bed.BedCode = code;
        bed.Status = status;
        await db.SaveOrConflictAsync(DuplicateMessage(code), ct);
        await tx.CommitAsync(ct);

        var occupied = await db.Contracts.Where(ContractOverlap.ActiveOn(today)).AnyAsync(c => c.BedId == id, ct);
        return new BedDto(bed.Id, bed.RoomId, bed.BedCode, bed.Status.ToString(), occupied, null);
    }

    /// <summary>D-05: giuong da tung co hop dong (moi trang thai) -> 409; chua co -> xoa cung.</summary>
    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        var bed = await db.Beds.FirstOrDefaultAsync(b => b.Id == id, ct) ?? throw NotFound(id);
        if (await db.Contracts.AnyAsync(c => c.BedId == id, ct))
            throw HousingException.Conflict("Giuong da co hop dong, khong xoa duoc. Hay chuyen sang Maintenance.");

        db.Beds.Remove(bed);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (HousingDb.IsForeignKeyViolation(ex))
        {
            throw HousingException.Conflict("Giuong dang duoc du lieu khac tham chieu, khong xoa duoc.");
        }
    }

    private async Task EnsureUniqueCodeAsync(int roomId, string code, int? exceptId, CancellationToken ct)
    {
        if (await db.Beds.AnyAsync(b => b.RoomId == roomId && b.BedCode == code && b.Id != exceptId, ct))
            throw HousingException.Conflict(DuplicateMessage(code));
    }

    private static string DuplicateMessage(string code) => $"Giuong '{code}' da ton tai trong phong nay.";
    private static HousingException NotFound(int id) => HousingException.NotFound($"Khong tim thay giuong {id}.");
    private static HousingException RoomNotFound(int id) => HousingException.NotFound($"Khong tim thay phong {id}.");
}
