using System.Linq.Expressions;
using Dorm.Infrastructure.Modules.Housing.Entities;

namespace Dorm.Application.Modules.Housing.Services;

/// <summary>
/// Ham kiem trung khoang ngay dung chung cho Beds (Phase 03) va Contracts (Phase 06).
/// BR-11: [S1, E1] trung [S2, E2] khi S1 &lt;= E2 va S2 &lt;= E1 (tinh ca ngay dau va ngay cuoi).
/// Hai khoang ke nhau (E1 + 1 ngay = S2) KHONG trung.
/// </summary>
public static class ContractOverlap
{
    public static bool Overlaps(DateOnly start1, DateOnly end1, DateOnly start2, DateOnly end2) =>
        start1 <= end2 && start2 <= end1;

    /// <summary>Contract Active trung khoang [from, to] (dich ra SQL).</summary>
    public static Expression<Func<Contract, bool>> ActiveOverlapping(DateOnly from, DateOnly to) =>
        c => c.Status == ContractStatus.Active && c.StartDate <= to && from <= c.EndDate;

    /// <summary>BR-06: Contract Active phu ngay D (StartDate &lt;= D &lt;= EndDate).</summary>
    public static Expression<Func<Contract, bool>> ActiveOn(DateOnly day) => ActiveOverlapping(day, day);

    /// <summary>BR-05: Contract Active con hieu luc tu hom nay tro di (EndDate &gt;= hom nay).</summary>
    public static Expression<Func<Contract, bool>> ActiveNotEnded(DateOnly today) =>
        c => c.Status == ContractStatus.Active && c.EndDate >= today;
}
