using Dorm.Infrastructure.Common;

namespace Dorm.Infrastructure.Modules.Billing.Entities;

/// <summary>Bieu gia dien/nuoc. Moi loai chi co 1 tariff hien hanh (EffectiveTo = null).</summary>
public class Tariff : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public UtilityType UtilityType { get; set; }
    /// <summary>VND tren 1 don vi (kWh hoac m3).</summary>
    public decimal UnitPrice { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
}
