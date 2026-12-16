using System.Linq.Expressions;
using Dorm.Infrastructure.Modules.Housing.Entities;

namespace Dorm.Application.Modules.Housing.Services;

/// <summary>
/// Ham kiem trung khoang ngay va dem cho o theo Capacity (D-99).
/// [S1, E1] trung [S2, E2] khi S1 &lt;= E2 va S2 &lt;= E1 (tinh ca ngay dau va ngay cuoi).
/// Hai khoang ke nhau (E1 + 1 ngay = S2) KHONG trung.
/// </summary>
public static class ContractOverlap
{
    public static bool Overlaps(DateOnly start1, DateOnly end1, DateOnly start2, DateOnly end2) =>
        start1 <= end2 && start2 <= end1;

    // D-99: moi hop dong (ca Terminated) giu cho tu StartDate den EndDate. Terminate cat EndDate = TerminatedAt
    // (BR-15) nen cho chi trong tu ngay hom sau, ke ca khi TerminatedAt con o tuong lai.

    /// <summary>Contract trung khoang [from, to] (dich ra SQL).</summary>
    public static Expression<Func<Contract, bool>> Overlapping(DateOnly from, DateOnly to) =>
        c => c.StartDate <= to && from <= c.EndDate;

    /// <summary>BR-06: Contract phu ngay D (StartDate &lt;= D &lt;= EndDate).</summary>
    public static Expression<Func<Contract, bool>> CoveringDay(DateOnly day) => Overlapping(day, day);

    /// <summary>BR-05: Contract chua ket thuc (EndDate &gt;= hom nay).</summary>
    public static Expression<Func<Contract, bool>> NotEnded(DateOnly today) => c => c.EndDate >= today;

    /// <summary>
    /// So hop dong chong nhau nhieu nhat tai mot ngay bat ky trong [from, to]. So hop dong phu ngay D chi tang
    /// tai ngay bat dau cua mot hop dong, nen chi can xet <paramref name="from"/> va moi StartDate nam trong
    /// (from, to]. Dem tong so hop dong trung khoang se sai: hai hop dong khong chong nhau khong chiem cho cung luc.
    /// </summary>
    public static int MaxConcurrent(IEnumerable<(DateOnly Start, DateOnly End)> stays, DateOnly from, DateOnly to)
    {
        var list = stays.Where(s => Overlaps(s.Start, s.End, from, to)).ToList();
        var days = list.Select(s => s.Start).Where(d => d > from).Append(from).Distinct();
        var max = 0;
        foreach (var day in days)
            max = Math.Max(max, list.Count(s => s.Start <= day && day <= s.End));
        return max;
    }

    /// <summary>BR-11: phong con it nhat mot cho tai moi ngay cua [from, to].</summary>
    public static bool HasRoom(IEnumerable<(DateOnly Start, DateOnly End)> stays, DateOnly from, DateOnly to, int capacity) =>
        MaxConcurrent(stays, from, to) < capacity;

    /// <summary>BR-02: so nguoi o chong nhau nhieu nhat tu hom nay tro di (khong gioi han ngay cuoi).</summary>
    public static int MaxConcurrentFrom(IEnumerable<(DateOnly Start, DateOnly End)> stays, DateOnly today) =>
        MaxConcurrent(stays, today, DateOnly.MaxValue);
}
