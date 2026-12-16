using Dorm.Application.Common;
using Dorm.Application.Modules.Housing._Temp;
using Dorm.Application.Modules.Housing.Dtos;
using Dorm.Application.Modules.Housing.Validators;
using Dorm.Infrastructure.Modules.Housing.Entities;
using Dorm.Infrastructure.Persistence;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Dorm.Application.Modules.Housing.Services;

public interface IBuildingService
{
    Task<PagedResult<BuildingDto>> ListAsync(BuildingListQuery query, CancellationToken ct = default);
    Task<BuildingDto> GetAsync(int id, CancellationToken ct = default);
    Task<BuildingDto> CreateAsync(CreateBuildingRequest request, CancellationToken ct = default);
    Task<BuildingDto> UpdateAsync(int id, UpdateBuildingRequest request, CancellationToken ct = default);
    Task DeleteAsync(int id, CancellationToken ct = default);
}

/// <summary>
/// Mau CRUD chuan cua nhom (docs/CRUD-PATTERN.md): validate -> kiem rule -> EF -> DTO.
/// Loi nghiep vu nem HousingException (404/409 + ruleCode), loi dau vao nem ValidationException (400).
/// </summary>
public class BuildingService(
    AppDbContext db,
    TimeProvider clock,
    IValidator<BuildingListQuery> listValidator,
    IValidator<CreateBuildingRequest> createValidator,
    IValidator<UpdateBuildingRequest> updateValidator) : IBuildingService
{
    public async Task<PagedResult<BuildingDto>> ListAsync(BuildingListQuery query, CancellationToken ct = default)
    {
        await listValidator.ValidateAndThrowAsync(query, ct);

        var q = db.Buildings.AsNoTracking();
        q = q.ByActivity(query.IsActive, query.Status, b => b.IsActive, b => !b.IsActive);
        var search = query.Search?.Trim();
        if (!string.IsNullOrEmpty(search))
        {
            var pattern = HousingDb.ContainsPattern(search);
            q = q.Where(b => EF.Functions.ILike(b.Code, pattern, HousingDb.LikeEscapeCharacter)
                || EF.Functions.ILike(b.Name, pattern, HousingDb.LikeEscapeCharacter));
        }

        var desc = HousingDb.IsDesc(query);
        q = query.Sort?.ToLowerInvariant() switch
        {
            "name" => q.SortBy(b => b.Name, desc),
            "createdat" => q.SortBy(b => b.CreatedAt, desc),
            _ => q.SortBy(b => b.Code, desc),
        };
        return await q.ToPagedAsync(query, ToDto, ct);
    }

    public async Task<BuildingDto> GetAsync(int id, CancellationToken ct = default) =>
        await db.Buildings.AsNoTracking().Where(b => b.Id == id).Select(ToDto).FirstOrDefaultAsync(ct)
        ?? throw NotFound(id);

    public async Task<BuildingDto> CreateAsync(CreateBuildingRequest request, CancellationToken ct = default)
    {
        await createValidator.ValidateAndThrowAsync(request, ct);
        var code = request.Code.Trim();
        if (await db.Buildings.AnyAsync(b => b.Code == code, ct))
            throw HousingException.Conflict($"Ma toa '{code}' da ton tai.");

        var building = new Building { Code = code, Name = request.Name.Trim(), Address = request.Address?.Trim(), IsActive = true };
        db.Buildings.Add(building);
        await db.SaveOrConflictAsync($"Ma toa '{code}' da ton tai.", ct);
        return await GetAsync(building.Id, ct);
    }

    public async Task<BuildingDto> UpdateAsync(int id, UpdateBuildingRequest request, CancellationToken ct = default)
    {
        await updateValidator.ValidateAndThrowAsync(request, ct);

        // Khoa dong Building: tranh vua vo hieu hoa vua tao hop dong (BR-05).
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.LockBuildingAsync(id, ct);
        var building = await db.Buildings.FirstOrDefaultAsync(b => b.Id == id, ct) ?? throw NotFound(id);

        var code = request.Code.Trim();
        if (await db.Buildings.AnyAsync(b => b.Code == code && b.Id != id, ct))
            throw HousingException.Conflict($"Ma toa '{code}' da ton tai.");

        // BR-05 kiem ca o PUT (khong chi DELETE): tat IsActive khi con hop dong Active chua het han -> 409.
        if (building.IsActive && !request.IsActive) await EnsureNoActiveContractsAsync(id, ct);

        building.Code = code;
        building.Name = request.Name.Trim();
        building.Address = request.Address?.Trim();
        building.IsActive = request.IsActive;
        await db.SaveOrConflictAsync($"Ma toa '{code}' da ton tai.", ct);
        await tx.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    /// <summary>
    /// D-101: chi xoa cung toa chua co phong nao; con phong thi 409 BR-05 va huong dan xoa het phong hoac chuyen Inactive.
    /// Khong tu chuyen Inactive.
    /// </summary>
    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.LockBuildingAsync(id, ct);
        var building = await db.Buildings.FirstOrDefaultAsync(b => b.Id == id, ct) ?? throw NotFound(id);
        if (await db.Rooms.AnyAsync(r => r.BuildingId == id, ct))
            throw HousingException.Rule("BR-05",
                $"Building {building.Code} still has rooms, so it cannot be deleted. Delete its rooms first, or set the building to Inactive.");

        try { await db.Buildings.Where(b => b.Id == id).ExecuteDeleteAsync(ct); }
        catch (Exception ex) when (HousingDb.IsForeignKeyViolation(ex))
        {
            throw HousingException.Rule("BR-05",
                $"Building {building.Code} is referenced by other data, so it cannot be deleted. Set it to Inactive instead.");
        }
        await tx.CommitAsync(ct);
    }

    private async Task EnsureNoActiveContractsAsync(int buildingId, CancellationToken ct)
    {
        var today = HousingTime.Today(clock);
        if (await db.Contracts.Where(ContractOverlap.NotEnded(today)).AnyAsync(c => c.Room.BuildingId == buildingId, ct))
            throw HousingException.Rule("BR-05", "Khong the vo hieu hoa toa khi con hop dong Active co EndDate >= hom nay.");
    }

    private static HousingException NotFound(int id) => HousingException.NotFound($"Khong tim thay toa nha {id}.");

    private static readonly System.Linq.Expressions.Expression<Func<Building, BuildingDto>> ToDto = b =>
        new BuildingDto(b.Id, b.Code, b.Name, b.Address, b.IsActive,
            b.Rooms.Count, b.Rooms.Sum(r => r.Capacity));
}
