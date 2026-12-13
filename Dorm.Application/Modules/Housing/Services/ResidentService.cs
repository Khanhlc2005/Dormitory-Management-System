using System.Linq.Expressions;
using Dorm.Application.Common;
using Dorm.Application.Modules.Housing.Dtos;
using Dorm.Application.Modules.Housing.Validators;
using Dorm.Infrastructure.Common;
using Dorm.Infrastructure.Modules.Access;
using Dorm.Infrastructure.Modules.Housing.Entities;
using Dorm.Infrastructure.Persistence;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Dorm.Application.Modules.Housing.Services;

/// <summary>Nguoi goi API. Resident chi thao tac tren ho so cua minh (OwnUserId != null).</summary>
public record ResidentCaller(int UserId, bool IsResident)
{
    public int? OwnUserId => IsResident ? UserId : null;
}

public interface IResidentService
{
    Task<PagedResult<ResidentDto>> ListAsync(ResidentListQuery query, ResidentCaller caller, CancellationToken ct = default);
    Task<ResidentDto> GetAsync(int id, ResidentCaller caller, CancellationToken ct = default);
    Task<ResidentDto> UpdateAsync(int id, UpdateResidentRequest request, ResidentCaller caller, CancellationToken ct = default);
    Task<ResidentDto> ApproveAsync(int id, ApproveResidentRequest request, ResidentCaller caller, CancellationToken ct = default);
    Task<ResidentDto> RejectAsync(int id, RejectResidentRequest request, ResidentCaller caller, CancellationToken ct = default);
}

public class ResidentService(
    AppDbContext db,
    UserManager<AppUser> users,
    ICurrentUserAccessor currentUser,
    TimeProvider clock,
    IValidator<ResidentListQuery> listValidator,
    IValidator<UpdateResidentRequest> updateValidator,
    IValidator<ApproveResidentRequest> approveValidator,
    IValidator<RejectResidentRequest> rejectValidator) : IResidentService
{
    public async Task<PagedResult<ResidentDto>> ListAsync(ResidentListQuery query, ResidentCaller caller, CancellationToken ct = default)
    {
        await listValidator.ValidateAndThrowAsync(query, ct);

        var q = db.Residents.AsNoTracking();
        if (caller.OwnUserId is { } own) q = q.Where(r => r.UserId == own);
        if (query.Status is { } status)
        {
            var parsed = ResidentStatusNames.Parse(status);
            q = q.Where(r => r.Status == parsed);
        }
        var search = query.Search?.Trim();
        if (!string.IsNullOrEmpty(search))
        {
            var pattern = HousingDb.ContainsPattern(search);
            q = q.Where(r => EF.Functions.ILike(r.FullName, pattern, HousingDb.LikeEscapeCharacter)
                || EF.Functions.ILike(r.StudentCode, pattern, HousingDb.LikeEscapeCharacter)
                || EF.Functions.ILike(r.Email, pattern, HousingDb.LikeEscapeCharacter));
        }

        var desc = HousingDb.IsDesc(query);
        q = query.Sort?.ToLowerInvariant() switch
        {
            "studentcode" => q.SortBy(r => r.StudentCode, desc),
            "email" => q.SortBy(r => r.Email, desc),
            "createdat" => q.SortBy(r => r.CreatedAt, desc),
            _ => q.SortBy(r => r.FullName, desc),
        };
        return await q.ToPagedAsync(query, ToDto, ct);
    }

    public async Task<ResidentDto> GetAsync(int id, ResidentCaller caller, CancellationToken ct = default)
    {
        var dto = await db.Residents.AsNoTracking().Where(r => r.Id == id).Select(ToDto).FirstOrDefaultAsync(ct)
            ?? throw NotFound(id);
        EnsureOwner(dto.UserId, caller);
        return dto;
    }

    public async Task<ResidentDto> UpdateAsync(int id, UpdateResidentRequest request, ResidentCaller caller, CancellationToken ct = default)
    {
        await updateValidator.ValidateAndThrowAsync(request, ct);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var resident = await LockAndLoadAsync(id, ct);
        EnsureOwner(resident.UserId, caller);
        var newStatus = request.Status is null ? resident.Status : ResidentStatusNames.Parse(request.Status);
        var statusChanged = newStatus != resident.Status;

        if (caller.IsResident)
        {
            if (statusChanged)
                throw new ForbiddenException("You are not allowed to change the profile status.");
            // BR-07: ho so chua duoc duyet (hoac da ngung) chi duoc xem.
            if (resident.Status != ResidentStatus.Approved)
                throw new ForbiddenException("BR-07: The profile is not approved or is inactive, so it can only be viewed.");
        }
        else if (statusChanged)
        {
            await EnsureCanDeactivateAsync(resident, newStatus, ct);
        }

        var email = ResidentRules.NormalizeEmail(request.Email);
        var fullName = request.FullName.Trim();
        if (email != resident.Email && await db.Residents.AnyAsync(r => r.Id != id && r.Email.ToLower() == email, ct))
            throw DuplicateFieldException.Email();

        using var action = statusChanged ? currentUser.BeginAction("DeactivateResident") : null;

        // Email la ten dang nhap: doi ho so thi doi ca tai khoan Identity trong cung transaction.
        var user = await users.FindByIdAsync(resident.UserId.ToString())
            ?? throw new NotFoundException($"Resident account {resident.UserId} was not found.");
        var emailChanged = !string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase);
        if (emailChanged || user.FullName != fullName)
        {
            if (emailChanged)
            {
                var other = await users.FindByEmailAsync(email);
                if (other is not null && other.Id != user.Id) throw DuplicateFieldException.Email();
                user.Email = email;
                user.UserName = email;
            }
            user.FullName = fullName;
            var result = await users.UpdateAsync(user);
            if (!result.Succeeded)
                throw new ConflictException("Could not update the account: " + string.Join(", ", result.Errors.Select(e => e.Code)));
        }

        resident.FullName = fullName;
        resident.DateOfBirth = request.DateOfBirth;
        resident.Phone = request.Phone;
        resident.Email = email;
        resident.Status = newStatus;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(id, caller, ct);
    }

    public async Task<ResidentDto> ApproveAsync(int id, ApproveResidentRequest request, ResidentCaller caller, CancellationToken ct = default)
    {
        await approveValidator.ValidateAndThrowAsync(request, ct);
        return await ReviewAsync(id, ResidentStatus.Approved, "ApproveResident", request.ReviewNote, caller, ct);
    }

    public async Task<ResidentDto> RejectAsync(int id, RejectResidentRequest request, ResidentCaller caller, CancellationToken ct = default)
    {
        await rejectValidator.ValidateAndThrowAsync(request, ct);
        return await ReviewAsync(id, ResidentStatus.Rejected, "RejectResident", request.ReviewNote, caller, ct);
    }

    /// <summary>BR-08: chi tu Pending; khoa dong de hai Admin khong duyet/tu choi cung luc.</summary>
    private async Task<ResidentDto> ReviewAsync(int id, ResidentStatus target, string actionName, string? note,
        ResidentCaller caller, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var resident = await LockAndLoadAsync(id, ct);
        if (resident.Status != ResidentStatus.Pending)
            throw new BusinessRuleException("BR-08", $"Only Pending profiles can be approved or rejected (current status: {resident.Status}).");

        using (currentUser.BeginAction(actionName))
        {
            resident.Status = target;
            resident.ReviewedBy = caller.UserId;
            resident.ReviewedAt = clock.GetUtcNow().UtcDateTime;
            resident.ReviewNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
            await db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
        return await GetAsync(id, caller, ct);
    }

    /// <summary>Qua PUT chi co mot chuyen trang thai: Approved sang Inactive, khi khong con hop dong EndDate >= hom nay.</summary>
    private async Task EnsureCanDeactivateAsync(Resident resident, ResidentStatus newStatus, CancellationToken ct)
    {
        if (resident.Status != ResidentStatus.Approved || newStatus != ResidentStatus.Inactive)
            throw new BusinessRuleException("BR-09",
                $"Cannot change {resident.Status} to {newStatus}: only Approved to Inactive is allowed here.");

        var today = HousingTime.Today(clock);
        // Tinh ca hop dong Terminated: ngay cham dut chua qua thi cu dan van dang o.
        if (await db.Contracts.AnyAsync(c => c.ResidentId == resident.Id && c.EndDate >= today, ct))
            throw new BusinessRuleException("BR-09", "The resident still has a contract that ends today or later.");
    }

    private async Task<Resident> LockAndLoadAsync(int id, CancellationToken ct)
    {
        await db.LockResidentAsync(id, ct);
        return await db.Residents.FirstOrDefaultAsync(r => r.Id == id, ct) ?? throw NotFound(id);
    }

    private static void EnsureOwner(int residentUserId, ResidentCaller caller)
    {
        if (caller.OwnUserId is { } own && own != residentUserId)
            throw new ForbiddenException("You can only view and edit your own profile.");
    }

    private static NotFoundException NotFound(int id) => new($"Resident {id} was not found.");

    private static readonly Expression<Func<Resident, ResidentDto>> ToDto = r =>
        new ResidentDto(r.Id, r.UserId, r.StudentCode, r.FullName, r.DateOfBirth, r.Phone, r.Email,
            r.Status.ToString(), r.ReviewedBy, r.ReviewedAt, r.ReviewNote);
}
