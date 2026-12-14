using Dorm.Application.Modules.Access.Dtos;
using Dorm.Application.Modules.Housing.Dtos;
using Dorm.Application.Modules.Housing.Services;
using Dorm.Infrastructure.Modules.Access;
using Dorm.Infrastructure.Modules.Housing.Entities;
using Dorm.Infrastructure.Persistence;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Dorm.Application.Modules.Access.Services;

public interface IRegistrationService
{
    Task<ResidentDto> RegisterAsync(RegisterRequest request, CancellationToken ct = default);
}

/// <summary>BR-07: tai khoan Identity (role Resident) va ho so Pending tao trong cung mot transaction.</summary>
public class RegistrationService(
    AppDbContext db,
    UserManager<AppUser> users,
    IValidator<RegisterRequest> validator) : IRegistrationService
{
    public async Task<ResidentDto> RegisterAsync(RegisterRequest request, CancellationToken ct = default)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        var email = ResidentRules.NormalizeEmail(request.Email);
        var studentCode = ResidentRules.NormalizeStudentCode(request.StudentCode);
        var fullName = request.FullName.Trim();

        if (await users.FindByEmailAsync(email) is not null
            || await db.Residents.AnyAsync(r => r.Email.ToLower() == email, ct))
            throw DuplicateFieldException.Email();
        if (await db.Residents.AnyAsync(r => r.StudentCode.ToUpper() == studentCode, ct))
            throw DuplicateFieldException.StudentCode();

        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);

            var user = new AppUser { UserName = email, Email = email, FullName = fullName, IsActive = true };
            var created = await users.CreateAsync(user, request.Password);
            if (!created.Succeeded)
            {
                if (created.Errors.Any(e => e.Code is "DuplicateEmail" or "DuplicateUserName"))
                    throw DuplicateFieldException.Email();
                throw new ValidationException(created.Errors.Select(e =>
                    new ValidationFailure(nameof(request.Password), e.Description)));
            }
            if (!(await users.AddToRoleAsync(user, Roles.Resident)).Succeeded)
                throw new InvalidOperationException("Khong gan duoc role Resident cho tai khoan moi.");

            var resident = new Resident
            {
                UserId = user.Id, StudentCode = studentCode, FullName = fullName,
                DateOfBirth = request.DateOfBirth, Phone = request.Phone, Email = email,
                Status = ResidentStatus.Pending,
            };
            db.Residents.Add(resident);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            return new ResidentDto(resident.Id, user.Id, resident.StudentCode, resident.FullName, resident.DateOfBirth,
                resident.Phone, resident.Email, resident.Status.ToString(), null, null, null);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } pg)
        {
            // Hai request dang ky cung luc: unique index chan request thu hai.
            throw pg.ConstraintName?.Contains("StudentCode") == true
                ? DuplicateFieldException.StudentCode()
                : DuplicateFieldException.Email();
        }
    }
}
