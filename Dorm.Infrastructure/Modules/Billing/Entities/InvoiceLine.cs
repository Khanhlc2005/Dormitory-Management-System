using Dorm.Infrastructure.Common;

namespace Dorm.Infrastructure.Modules.Billing.Entities;

/// <summary>Dong chi tiet hoa don: tien phong, dien, nuoc. Giup kiem tay tung dong.</summary>
public class InvoiceLine : BaseEntity
{
    public int InvoiceId { get; set; }
    public InvoiceLineType LineType { get; set; }
    public string Description { get; set; } = string.Empty;
    /// <summary>Rent: ty le ngay o; Electricity/Water: phan tieu thu duoc chia.</summary>
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Amount { get; set; }
    /// <summary>Null voi dong Rent.</summary>
    public int? ReadingId { get; set; }

    public Invoice Invoice { get; set; } = null!;
    public UtilityReading? Reading { get; set; }
}
