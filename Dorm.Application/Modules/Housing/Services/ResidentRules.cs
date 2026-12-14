using System.Linq.Expressions;
using Dorm.Application.Common;
using Dorm.Infrastructure.Modules.Housing.Entities;

namespace Dorm.Application.Modules.Housing.Services;

/// <summary>Quy tac Resident dung chung (Phase 05 va tao hop dong o Phase 06).</summary>
public static class ResidentRules
{
    public const int MinAge = 16;

    /// <summary>BR-10: du 16 tuoi, tinh ca dung ngay sinh nhat.</summary>
    public static bool IsOldEnough(DateOnly dateOfBirth, DateOnly today) => dateOfBirth <= today.AddYears(-MinAge);

    /// <summary>BR-09: chi Resident Approved moi duoc tao hop dong.</summary>
    public static void EnsureCanHaveContract(ResidentStatus status)
    {
        if (status != ResidentStatus.Approved)
            throw new BusinessRuleException("BR-09", "Only Approved residents can have a contract.");
    }

    /// <summary>
    /// D-85: hop dong con chan Inactive khi ngay ket thuc thuc te >= hom nay. Hop dong Terminated ket thuc
    /// vao TerminatedAt (thieu thi dung EndDate), cac trang thai khac dung EndDate. EF dich duoc sang SQL.
    /// </summary>
    public static Expression<Func<Contract, bool>> BlocksDeactivation(int residentId, DateOnly today) => c =>
        c.ResidentId == residentId
        && (c.Status == ContractStatus.Terminated ? c.TerminatedAt ?? c.EndDate : c.EndDate) >= today;

    /// <summary>StudentCode luu IN HOA, email luu chu thuong de unique index khong phan biet hoa thuong (BR-10).</summary>
    public static string NormalizeStudentCode(string value) => value.Trim().ToUpperInvariant();

    public static string NormalizeEmail(string value) => value.Trim().ToLowerInvariant();
}

/// <summary>409 gan voi mot o nhap (BR-10), de FE hien loi ngay tai o do.</summary>
public sealed class DuplicateFieldException(string field, string message)
    : AppException(409, "Conflict", $"BR-10: {message}", "BR-10",
        new Dictionary<string, string[]> { [field] = [message] })
{
    public static DuplicateFieldException Email() => new("Email", "This email is already in use.");

    public static DuplicateFieldException StudentCode() => new("StudentCode", "This student code is already registered.");
}
