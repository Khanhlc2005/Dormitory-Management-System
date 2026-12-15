namespace Dorm.Infrastructure.Modules.Housing.Entities;

/// <summary>Khong co Occupied: tinh tu Contract (BR-06).</summary>
public enum BedStatus { Available, Maintenance }

public enum FurnitureStatus { Available, Broken }

public enum ResidentStatus { Pending, Approved, Rejected, Inactive }

/// <summary>Khong co Expired: tinh tu ngay (BR-16).</summary>
public enum ContractStatus { Active, Terminated }
