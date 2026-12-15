using System.Linq.Expressions;
using Dorm.Application.Common;
using Dorm.Application.Modules.Housing.Dtos;
using Dorm.Application.Modules.Housing.Validators;
using Dorm.Infrastructure.Common;
using Dorm.Infrastructure.Modules.Housing.Entities;
using Dorm.Infrastructure.Persistence;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Dorm.Application.Modules.Housing.Services;

public interface IContractService
{
    Task<PagedResult<ContractDto>> ListAsync(ContractListQuery query, ResidentCaller caller, CancellationToken ct = default);
    Task<ContractDto> GetAsync(int id, ResidentCaller caller, CancellationToken ct = default);
    Task<ContractDto> CreateAsync(CreateContractRequest request, CancellationToken ct = default);
    Task<ContractDto> TerminateAsync(int id, TerminateContractRequest request, CancellationToken ct = default);
}

public class ContractService(
    AppDbContext db,
    ICurrentUserAccessor currentUser,
    TimeProvider clock,
    IValidator<ContractListQuery> listValidator,
    IValidator<CreateContractRequest> createValidator,
    IValidator<TerminateContractRequest> terminateValidator) : IContractService
{
    /// <summary>Ten exclusion constraint trong migration M1_ContractNoOverlap.</summary>
    public const string BedPeriodConstraint = "ex_contracts_bed_period";
    public const string ResidentPeriodConstraint = "ex_contracts_resident_period";

    private const string BedOverlapMessage = "The bed already has a contract that overlaps this period.";
    private const string ResidentOverlapMessage = "The resident already has a contract that overlaps this period.";

    public async Task<PagedResult<ContractDto>> ListAsync(ContractListQuery query, ResidentCaller caller, CancellationToken ct = default)
    {
        await listValidator.ValidateAndThrowAsync(query, ct);
        var today = HousingTime.Today(clock);

        var q = db.Contracts.AsNoTracking();
        if (caller.OwnUserId is { } own) q = q.Where(c => c.Resident.UserId == own);
        if (query.ResidentId is { } residentId) q = q.Where(c => c.ResidentId == residentId);
        if (query.BedId is { } bedId) q = q.Where(c => c.BedId == bedId);
        if (query.RoomId is { } roomId) q = q.Where(c => c.Bed.RoomId == roomId);

        // BR-16: Expired khong duoc luu, tinh tu EndDate.
        if (query.Status is { } status)
            q = ContractStatusNames.Canonical(status) switch
            {
                ContractStatusNames.Active => q.Where(c => c.Status == ContractStatus.Active && c.EndDate >= today),
                ContractStatusNames.Expired => q.Where(c => c.Status == ContractStatus.Active && c.EndDate < today),
                _ => q.Where(c => c.Status == ContractStatus.Terminated),
            };

        var search = query.Search?.Trim();
        if (!string.IsNullOrEmpty(search))
        {
            var pattern = HousingDb.ContainsPattern(search);
            q = q.Where(c => EF.Functions.ILike(c.Resident.FullName, pattern, HousingDb.LikeEscapeCharacter)
                || EF.Functions.ILike(c.Resident.StudentCode, pattern, HousingDb.LikeEscapeCharacter)
                || EF.Functions.ILike(c.Bed.BedCode, pattern, HousingDb.LikeEscapeCharacter)
                || EF.Functions.ILike(c.Bed.Room.RoomNumber, pattern, HousingDb.LikeEscapeCharacter));
        }

        // Mac dinh: hop dong moi nhat truoc.
        var desc = query.Sort is null || HousingDb.IsDesc(query);
        q = query.Sort?.ToLowerInvariant() switch
        {
            "enddate" => q.SortBy(c => c.EndDate, desc),
            "residentname" => q.SortBy(c => c.Resident.FullName, desc),
            "createdat" => q.SortBy(c => c.CreatedAt, desc),
            _ => q.SortBy(c => c.StartDate, desc),
        };
        return await q.ToPagedAsync(query, ToDto(today), ct);
    }

    public async Task<ContractDto> GetAsync(int id, ResidentCaller caller, CancellationToken ct = default)
    {
        if (caller.OwnUserId is { } own)
        {
            var ownerId = await db.Contracts.Where(c => c.Id == id).Select(c => (int?)c.Resident.UserId).FirstOrDefaultAsync(ct)
                ?? throw NotFound(id);
            if (ownerId != own) throw new ForbiddenException("You can only view your own contracts.");
        }
        return await LoadDtoAsync(id, ct);
    }

    /// <summary>
    /// BR-14: mot transaction, khoa dong Bed truoc roi Resident (thu tu co dinh, tranh deadlock), sau do moi
    /// kiem trung va insert. Exclusion constraint trong DB la lop chan thu hai.
    /// </summary>
    public async Task<ContractDto> CreateAsync(CreateContractRequest request, CancellationToken ct = default)
    {
        await createValidator.ValidateAndThrowAsync(request, ct);

        int contractId;
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            await db.LockBedAsync(request.BedId, ct);
            await db.LockResidentAsync(request.ResidentId, ct);

            var roomId = await db.Beds.Where(b => b.Id == request.BedId).Select(b => (int?)b.RoomId).FirstOrDefaultAsync(ct)
                ?? throw new NotFoundException($"Bed {request.BedId} was not found.");
            await db.ShareLockRoomAndBuildingAsync(roomId, ct);

            var bed = await db.Beds.AsNoTracking().Where(b => b.Id == request.BedId)
                .Select(b => new
                {
                    b.Status,
                    b.Room.MonthlyRentPerBed,
                    RoomActive = b.Room.IsActive,
                    BuildingActive = b.Room.Building.IsActive,
                })
                .FirstAsync(ct);
            var resident = await db.Residents.AsNoTracking().FirstOrDefaultAsync(r => r.Id == request.ResidentId, ct)
                ?? throw new NotFoundException($"Resident {request.ResidentId} was not found.");

            ResidentRules.EnsureCanHaveContract(resident.Status);
            if (bed.Status == BedStatus.Maintenance)
                throw new BusinessRuleException("BR-04", "The bed is under maintenance.");
            if (!bed.RoomActive || !bed.BuildingActive)
                throw new BusinessRuleException("BR-05", "The room or building of this bed is deactivated.");

            var overlapping = db.Contracts.Where(ContractOverlap.Overlapping(request.StartDate, request.EndDate));
            if (await overlapping.AnyAsync(c => c.BedId == request.BedId, ct))
                throw new BusinessRuleException("BR-11", BedOverlapMessage);
            if (await overlapping.AnyAsync(c => c.ResidentId == request.ResidentId, ct))
                throw new BusinessRuleException("BR-12", ResidentOverlapMessage);

            var contract = new Contract
            {
                ResidentId = request.ResidentId,
                BedId = request.BedId,
                RoomId = roomId,
                StartDate = request.StartDate,
                EndDate = request.EndDate,
                MonthlyRent = bed.MonthlyRentPerBed, // BR-13: sao chep gia tai thoi diem tao
                Status = ContractStatus.Active,
            };
            db.Contracts.Add(contract);
            using (currentUser.BeginAction("CreateContract"))
                await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            contractId = contract.Id;
        }
        catch (Exception ex) when (AsConflict(ex) is { } conflict)
        {
            throw conflict;
        }
        return await LoadDtoAsync(contractId, ct);
    }

    /// <summary>BR-15: EndDate = TerminatedAt, giuong trong tu ngay hom sau. Khong co endpoint sua ngay (BR-16, D-06).</summary>
    public async Task<ContractDto> TerminateAsync(int id, TerminateContractRequest request, CancellationToken ct = default)
    {
        await terminateValidator.ValidateAndThrowAsync(request, ct);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Khoa dong hop dong de hai request terminate cung luc khong cung thanh cong.
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"Contracts\" WHERE \"Id\" = {id} FOR UPDATE", ct);
        var contract = await db.Contracts.FirstOrDefaultAsync(c => c.Id == id, ct) ?? throw NotFound(id);

        if (contract.Status != ContractStatus.Active)
            throw new BusinessRuleException("BR-15", "The contract is already terminated.");
        if (request.TerminatedAt < contract.StartDate || request.TerminatedAt > contract.EndDate)
            throw new BusinessRuleException("BR-15",
                $"terminatedAt must be between {contract.StartDate:yyyy-MM-dd} and {contract.EndDate:yyyy-MM-dd}.");

        contract.Status = ContractStatus.Terminated;
        contract.TerminatedAt = request.TerminatedAt;
        contract.EndDate = request.TerminatedAt;
        contract.TerminationReason = request.Reason.Trim();
        using (currentUser.BeginAction("TerminateContract"))
            await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await LoadDtoAsync(id, ct);
    }

    /// <summary>Loi Postgres do tranh chap (constraint, deadlock, serialization) -> 409 thay vi 500.</summary>
    private static AppException? AsConflict(Exception ex)
    {
        var pg = ex as PostgresException ?? ex.InnerException as PostgresException
            ?? ex.InnerException?.InnerException as PostgresException;
        return pg switch
        {
            { SqlState: PostgresErrorCodes.ExclusionViolation, ConstraintName: BedPeriodConstraint } =>
                new BusinessRuleException("BR-11", BedOverlapMessage),
            { SqlState: PostgresErrorCodes.ExclusionViolation, ConstraintName: ResidentPeriodConstraint } =>
                new BusinessRuleException("BR-12", ResidentOverlapMessage),
            { SqlState: PostgresErrorCodes.DeadlockDetected or PostgresErrorCodes.SerializationFailure } =>
                new ConflictException("BR-14: Another change happened at the same time. Please try again.", "BR-14"),
            _ => null,
        };
    }

    private async Task<ContractDto> LoadDtoAsync(int id, CancellationToken ct) =>
        await db.Contracts.AsNoTracking().Where(c => c.Id == id).Select(ToDto(HousingTime.Today(clock))).FirstOrDefaultAsync(ct)
        ?? throw NotFound(id);

    private static NotFoundException NotFound(int id) => new($"Contract {id} was not found.");

    private static Expression<Func<Contract, ContractDto>> ToDto(DateOnly today) => c =>
        new ContractDto(c.Id, c.ResidentId, c.Resident.FullName, c.BedId, c.Bed.BedCode,
            c.Bed.RoomId, c.Bed.Room.RoomNumber, c.Bed.Room.BuildingId, c.Bed.Room.Building.Code,
            c.StartDate, c.EndDate, c.MonthlyRent, c.Status.ToString(),
            c.Status == ContractStatus.Terminated ? ContractStatusNames.Terminated
                : c.EndDate < today ? ContractStatusNames.Expired : ContractStatusNames.Active,
            c.TerminatedAt, c.TerminationReason);
}
