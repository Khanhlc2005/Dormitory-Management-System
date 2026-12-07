namespace Dorm.Infrastructure.Modules.Access;

/// <summary>Ten role (phai khop voi M2, M3).</summary>
public static class Roles
{
    public const string DormitoryAdmin = "DormitoryAdmin";
    public const string Resident = "Resident";
    public const string MaintenanceStaff = "MaintenanceStaff";
    public const string FinanceOfficer = "FinanceOfficer";
    public const string Manager = "Manager";

    public static readonly string[] All =
        [DormitoryAdmin, Resident, MaintenanceStaff, FinanceOfficer, Manager];

    // Nhom dung trong [Authorize(Roles = ...)]
    public const string ReadMasterData = DormitoryAdmin + "," + MaintenanceStaff + "," + FinanceOfficer + "," + Manager;
    public const string ReadPeopleData = DormitoryAdmin + "," + FinanceOfficer + "," + Manager + "," + Resident;
}
