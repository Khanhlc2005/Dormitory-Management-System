using Dorm.Infrastructure.Common;
using Dorm.Infrastructure.Modules.Access;

namespace Dorm.Infrastructure.Modules.Billing.Entities;

/// <summary>Thanh toan cho 1 hoa don. Khong sua, khong xoa (BR-35).</summary>
public class Payment : BaseEntity
{
    public int InvoiceId { get; set; }
    public decimal Amount { get; set; }
    /// <summary>UTC.</summary>
    public DateTime PaidAt { get; set; }
    public PaymentMethod Method { get; set; }
    /// <summary>Bat buoc voi BankTransfer (BR-34).</summary>
    public string? ReferenceNo { get; set; }
    /// <summary>User FinanceOfficer ghi nhan (BR-33).</summary>
    public int RecordedBy { get; set; }

    public Invoice Invoice { get; set; } = null!;
    public AppUser Recorder { get; set; } = null!;
}
