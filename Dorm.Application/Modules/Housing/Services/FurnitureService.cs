using Dorm.Application.Modules.Housing._Temp;
using Dorm.Application.Modules.Housing.Dtos;
using Dorm.Application.Modules.Housing.Validators;
using Dorm.Infrastructure.Modules.Housing.Entities;
using Dorm.Infrastructure.Persistence;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Dorm.Application.Modules.Housing.Services;

public interface IFurnitureService
{
    Task<IReadOnlyList<FurnitureDto>> ListAsync(int roomId, CancellationToken ct = default);
    Task<FurnitureDto> AddAsync(int roomId, AddFurnitureRequest request, CancellationToken ct = default);
    Task<FurnitureDto> ChangeStatusAsync(int id, ChangeFurnitureStatusRequest request, CancellationToken ct = default);
    Task DeleteAsync(int id, CancellationToken ct = default);
}

/// <summary>
/// D-100. Moi thao tac ghi chay trong transaction khoa dong Room (FOR UPDATE) de tach/gop dong khong bi hai
/// request cung luc lam sai so luong; unique (RoomId, lower(Name), Status) la lop chan thu hai.
/// </summary>
public class FurnitureService(
    AppDbContext db,
    IValidator<AddFurnitureRequest> addValidator,
    IValidator<ChangeFurnitureStatusRequest> statusValidator) : IFurnitureService
{
    public async Task<IReadOnlyList<FurnitureDto>> ListAsync(int roomId, CancellationToken ct = default)
    {
        if (!await db.Rooms.AnyAsync(r => r.Id == roomId, ct)) throw RoomNotFound(roomId);
        var rows = await db.RoomFurniture.AsNoTracking().Where(f => f.RoomId == roomId).ToListAsync(ct);
        return rows.OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase).ThenBy(f => f.Status).Select(ToDto).ToList();
    }

    public async Task<FurnitureDto> AddAsync(int roomId, AddFurnitureRequest request, CancellationToken ct = default)
    {
        await addValidator.ValidateAndThrowAsync(request, ct);
        var name = request.Name.Trim();
        var status = request.Status is null ? FurnitureStatus.Available : FurnitureStatusNames.Parse(request.Status);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.LockRoomAsync(roomId, ct);
        if (!await db.Rooms.AnyAsync(r => r.Id == roomId, ct)) throw RoomNotFound(roomId);

        var item = await FindAsync(roomId, name, status, ct);
        if (item is null)
        {
            item = new RoomFurniture { RoomId = roomId, Name = name, Quantity = request.Quantity, Status = status };
            db.RoomFurniture.Add(item);
        }
        else
        {
            EnsureWithinLimit(item, request.Quantity);
            item.Quantity += request.Quantity;
        }
        await SaveAsync(ct);
        await tx.CommitAsync(ct);
        return ToDto(item);
    }

    public async Task<FurnitureDto> ChangeStatusAsync(int id, ChangeFurnitureStatusRequest request, CancellationToken ct = default)
    {
        await statusValidator.ValidateAndThrowAsync(request, ct);
        var target = FurnitureStatusNames.Parse(request.Status);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var source = await LockAndLoadAsync(id, ct);

        if (source.Status == target)
            throw HousingException.Conflict($"'{source.Name}' is already {target}.");
        if (request.Quantity > source.Quantity)
            throw HousingException.Conflict(
                $"Cannot move {request.Quantity} of '{source.Name}': only {source.Quantity} are {source.Status}.");

        var existing = await FindAsync(source.RoomId, source.Name, target, ct);
        if (existing is not null) EnsureWithinLimit(existing, request.Quantity);

        RoomFurniture result;
        if (request.Quantity == source.Quantity)
        {
            if (existing is null)
            {
                source.Status = target; // chuyen het, khong co dong dich: doi trang thai tai cho
                result = source;
            }
            else
            {
                existing.Quantity += request.Quantity; // chuyen het vao dong da co: gop, bo dong nguon
                db.RoomFurniture.Remove(source);
                result = existing;
            }
        }
        else
        {
            source.Quantity -= request.Quantity; // chuyen mot phan: tach
            if (existing is null)
            {
                result = new RoomFurniture
                {
                    RoomId = source.RoomId, Name = source.Name, Quantity = request.Quantity, Status = target,
                };
                db.RoomFurniture.Add(result);
            }
            else
            {
                existing.Quantity += request.Quantity;
                result = existing;
            }
        }
        await SaveAsync(ct);
        await tx.CommitAsync(ct);
        return ToDto(result);
    }

    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var item = await LockAndLoadAsync(id, ct);
        if (BedRule.IsBed(item.Name))
        {
            var room = await db.Rooms.AsNoTracking().Where(r => r.Id == item.RoomId)
                .Select(r => new { r.RoomNumber, r.Capacity }).FirstAsync(ct);
            var remaining = await db.RoomFurniture.Where(f => f.RoomId == item.RoomId && f.Id != id)
                .ToListAsync(ct);
            var left = remaining.Where(f => BedRule.IsBed(f.Name)).Sum(f => f.Quantity);
            if (left < room.Capacity)
                throw HousingException.Rule("BR-01",
                    $"Room {room.RoomNumber} has Capacity {room.Capacity}, so it must keep at least {room.Capacity} 'Bed' items. " +
                    $"Deleting this row would leave {left}. Lower the room Capacity first, or add Bed items in the other status.");
        }
        db.RoomFurniture.Remove(item);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    /// <summary>Khoa dong Room chua mon do roi moi doc dong do, de khong doc so luong cu.</summary>
    private async Task<RoomFurniture> LockAndLoadAsync(int id, CancellationToken ct)
    {
        var roomId = await db.RoomFurniture.AsNoTracking().Where(f => f.Id == id).Select(f => (int?)f.RoomId)
            .FirstOrDefaultAsync(ct) ?? throw NotFound(id);
        await db.LockRoomAsync(roomId, ct);
        return await db.RoomFurniture.FirstOrDefaultAsync(f => f.Id == id, ct) ?? throw NotFound(id);
    }

    private Task<RoomFurniture?> FindAsync(int roomId, string name, FurnitureStatus status, CancellationToken ct)
    {
        var lower = name.ToLower();
        return db.RoomFurniture.FirstOrDefaultAsync(
            f => f.RoomId == roomId && f.Status == status && f.Name.ToLower() == lower, ct);
    }

    private static void EnsureWithinLimit(RoomFurniture item, int added)
    {
        if (item.Quantity + added > FurnitureLimits.MaxQuantity)
            throw HousingException.Conflict(
                $"'{item.Name}' would have {item.Quantity + added} items {item.Status}; the limit is {FurnitureLimits.MaxQuantity}.");
    }

    private async Task SaveAsync(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (HousingDb.IsUniqueViolation(ex))
        {
            throw HousingException.Conflict("The same furniture item was changed at the same time. Please try again.");
        }
    }

    private static FurnitureDto ToDto(RoomFurniture f) => new(f.Id, f.RoomId, f.Name, f.Quantity, f.Status.ToString());
    private static HousingException NotFound(int id) => HousingException.NotFound($"Furniture item {id} was not found.");
    private static HousingException RoomNotFound(int id) => HousingException.NotFound($"Room {id} was not found.");
}
