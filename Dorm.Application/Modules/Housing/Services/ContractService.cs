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
    /// <summary>Ten exclusion constraint trong migration M1_ContractNoOverlap (D-99: chi con constraint theo cu dan).</summary>
    public const string ResidentPeriodConstraint = "ex_contracts_resident_period";

    private const string ResidentOverlapMessage = "The resident already has a contract that overlaps this period.";

    public async Task<PagedResult<ContractDto>> ListAsync(ContractListQuery query, ResidentCaller caller, CancellationToken ct = default)
    {
        await listValidator.ValidateAndThrowAsync(query, ct);
        var today = HousingTime.Today(clock);

        var q = db.Contracts.AsNoTracking();
        if (caller.OwnUserId is { } own) q = q.Where(c => c.Resident.UserId == own);
        if (query.ResidentId is { } residentId) q = q.Where(c => c.ResidentId == residentId);
        if (query.RoomId is { } roomId) q = q.Where(c => c.RoomId == roomId);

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
                || EF.Functions.ILike(c.Room.RoomNumber, pattern, HousingDb.LikeEscapeCharacter));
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
    /// BR-14 (D-99): mot transaction, khoa dong Room (FOR UPDATE) roi Resident (FOR UPDATE) roi Building (FOR SHARE)
    /// theo thu tu co dinh de tranh deadlock, sau do moi dem cho o theo ngay va insert. Khoa Room la lop chan duy nhat
    /// cho BR-11; constraint theo cu dan trong DB la lop chan thu hai cho BR-12.
    /// </summary>
    public async Task<ContractDto> CreateAsync(CreateContractRequest request, CancellationToken ct = default)
    {
        await createValidator.ValidateAndThrowAsync(request, ct);

        int contractId;
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            await db.LockRoomAsync(request.RoomId, ct);
            await db.LockResidentAsync(request.ResidentId, ct);
            await db.ShareLockRoomAndBuildingAsync(request.RoomId, ct);

            var room = await db.Rooms.AsNoTracking().Where(r => r.Id == request.RoomId)
                .Select(r => new { r.Capacity, r.RoomNumber, r.MonthlyRentPerPerson, RoomActive = r.IsActive, BuildingActive = r.Building.IsActive })
                .FirstOrDefaultAsync(ct) ?? throw new NotFoundException($"Room {request.RoomId} was not found.");
            var resident = await db.Residents.AsNoTracking().FirstOrDefaultAsync(r => r.Id == request.ResidentId, ct)
                ?? throw new NotFoundException($"Resident {request.ResidentId} was not found.");

            ResidentRules.EnsureCanHaveContract(resident.Status);
            if (!room.RoomActive || !room.BuildingActive)
                throw new BusinessRuleException("BR-05", "The room or its building is deactivated.");

            // BR-11 (D-99): tai moi ngay cua khoang moi, so hop dong cua phong (ke ca Terminated) phai < Capacity.
            var stays = await db.Contracts.AsNoTracking().Where(c => c.RoomId == request.RoomId)
                .Where(ContractOverlap.Overlapping(request.StartDate, request.EndDate))
                .Select(c => new { c.StartDate, c.EndDate }).ToListAsync(ct);
            if (!ContractOverlap.HasRoom(stays.Select(s => (s.StartDate, s.EndDate)), request.StartDate, request.EndDate, room.Capacity))
                throw new BusinessRuleException("BR-11", FullMessage(room.RoomNumber, room.Capacity));
            if (await db.Contracts.Where(ContractOverlap.Overlapping(request.StartDate, request.EndDate))
                    .AnyAsync(c => c.ResidentId == request.ResidentId, ct))
                throw new BusinessRuleException("BR-12", ResidentOverlapMessage);

            var contract = new Contract
            {
                ResidentId = request.ResidentId,
                RoomId = request.RoomId,
                StartDate = request.StartDate,
                EndDate = request.EndDate,
                MonthlyRent = room.MonthlyRentPerPerson, // BR-13: sao chep gia tai thoi diem tao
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

    /// <summary>BR-15: EndDate = TerminatedAt, cho trong tu ngay hom sau. Khong co endpoint sua ngay (BR-16, D-06).</summary>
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
            { SqlState: PostgresErrorCodes.ExclusionViolation, ConstraintName: ResidentPeriodConstraint } =>
                new BusinessRuleException("BR-12", ResidentOverlapMessage),
            { SqlState: PostgresErrorCodes.DeadlockDetected or PostgresErrorCodes.SerializationFailure } =>
                new ConflictException("BR-14: Another change happened at the same time. Please try again.", "BR-14"),
            _ => null,
        };
    }

    private static string FullMessage(string roomNumber, int capacity) =>
        $"Room {roomNumber} has no free place on at least one day of this period (capacity {capacity}).";

    private async Task<ContractDto> LoadDtoAsync(int id, CancellationToken ct) =>
        await db.Contracts.AsNoTracking().Where(c => c.Id == id).Select(ToDto(HousingTime.Today(clock))).FirstOrDefaultAsync(ct)
        ?? throw NotFound(id);

    private static NotFoundException NotFound(int id) => new($"Contract {id} was not found.");

    private static Expression<Func<Contract, ContractDto>> ToDto(DateOnly today) => c =>
        new ContractDto(c.Id, c.ResidentId, c.Resident.FullName,
            c.RoomId, c.Room.RoomNumber, c.Room.BuildingId, c.Room.Building.Code,
            c.StartDate, c.EndDate, c.MonthlyRent, c.Status.ToString(),
            c.Status == ContractStatus.Terminated ? ContractStatusNames.Terminated
                : c.EndDate < today ? ContractStatusNames.Expired : ContractStatusNames.Active,
            c.TerminatedAt, c.TerminationReason);
}
