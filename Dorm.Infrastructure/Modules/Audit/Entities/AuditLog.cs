namespace Dorm.Infrastructure.Modules.Audit.Entities;

/// <summary>Nhat ky thao tac quan trong (tao/sua tariff, lap hoa don, thanh toan, import XML...).</summary>
public class AuditLog
{
    public long Id { get; set; }
    /// <summary>Id user lay tu claim "sub" (D-16); null neu he thong tu chay.</summary>
    public int? UserId { get; set; }
    /// <summary>Create, Update, Import, Pay, Cancel...</summary>
    public string Action { get; set; } = string.Empty;
    public string EntityName { get; set; } = string.Empty;
    public string? EntityKey { get; set; }
    public string? Detail { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
