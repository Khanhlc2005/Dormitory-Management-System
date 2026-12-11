using Dorm.Infrastructure.Common;
using Dorm.Infrastructure.Modules.Housing.Entities;

namespace Dorm.Infrastructure.Modules.Billing.Entities;

/// <summary>Hoa don thang M cua 1 hop dong. Moi (ContractId, Month) chi 1 hoa don chua huy (BR-30).</summary>
public class Invoice : BaseEntity
{
    public string InvoiceNo { get; set; } = string.Empty;
    public int ContractId { get; set; }
    public int ResidentId { get; set; }
    public int RoomId { get; set; }
    /// <summary>Luon la ngay 1 cua thang.</summary>
    public DateOnly Month { get; set; }
    public DateOnly IssueDate { get; set; }
    /// <summary>IssueDate + 10 ngay (BR-31).</summary>
    public DateOnly DueDate { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public InvoiceStatus Status { get; set; } = InvoiceStatus.Unpaid;
    public string? CancelReason { get; set; }

    public Contract Contract { get; set; } = null!;
    public Resident Resident { get; set; } = null!;
    public Room Room { get; set; } = null!;
    public List<InvoiceLine> Lines { get; set; } = [];
    public List<Payment> Payments { get; set; } = [];
}
