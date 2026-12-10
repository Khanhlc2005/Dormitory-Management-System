using Dorm.Application.Modules.Housing._Temp;

namespace Dorm.Application.Modules.Billing.Dtos;

public class TariffListQuery : ListQuery
{
    /// <summary>Electricity | Water</summary>
    public string? UtilityType { get; set; }
    /// <summary>true: chi lay tariff hien hanh (EffectiveTo = null).</summary>
    public bool? CurrentOnly { get; set; }
}

public record TariffDto(int Id, string Code, string UtilityType, decimal UnitPrice,
    DateOnly EffectiveFrom, DateOnly? EffectiveTo, bool IsCurrent);

/// <summary>Tao tariff moi: tariff hien hanh cung loai tu dong dong lai (EffectiveTo = EffectiveFrom - 1).</summary>
public record CreateTariffRequest(string Code, string UtilityType, decimal UnitPrice, DateOnly EffectiveFrom);

/// <summary>Khong doi UtilityType/EffectiveFrom; muon doi gia cua tariff da dung thi tao tariff moi (BR-18).</summary>
public record UpdateTariffRequest(string Code, decimal UnitPrice);
