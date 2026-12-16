using Dorm.Application.Common;
using Dorm.Application.Modules.Housing.Dtos;
using FluentValidation;

namespace Dorm.Application.Modules.Housing.Validators;

/// <summary>Quy uoc ma: chu IN HOA, so, dau gach ngang (vd A, A101, A101-1).</summary>
internal static class HousingFormats
{
    public const string CodePattern = "^[A-Z0-9][A-Z0-9-]*$";
    public const string CodeMessage = "Chi gom chu IN HOA, so va dau '-', bat dau bang chu hoac so.";
    public const int MaxCapacity = 20;
    public const decimal MaxRent = 999_999_999m;
}

/// <summary>Danh sach: sort chi nhan cot trong whitelist (khong nhan ten cot tuy y), order asc|desc, pageSize 1..100.</summary>
public abstract class ListQueryValidator<T> : AbstractValidator<T> where T : QueryParams
{
    protected ListQueryValidator(params string[] sortableFields)
    {
        RuleFor(x => x.Sort)
            .Must(s => s is null || sortableFields.Contains(s, StringComparer.OrdinalIgnoreCase))
            .WithMessage($"Sort chi nhan: {string.Join(", ", sortableFields)}.");
        RuleFor(x => x.Order)
            .Must(o => o is null || o.Equals("asc", StringComparison.OrdinalIgnoreCase) || o.Equals("desc", StringComparison.OrdinalIgnoreCase))
            .WithMessage("Order chi nhan asc hoac desc.");
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(100);
    }
}

public class BuildingListQueryValidator : ListQueryValidator<BuildingListQuery>
{
    public BuildingListQueryValidator() : base(BuildingSorts.All) =>
        RuleFor(x => x.Status).Must(ActiveFilter.IsValid).WithMessage(ActiveFilter.Message);
}

public class RoomListQueryValidator : ListQueryValidator<RoomListQuery>
{
    public RoomListQueryValidator() : base(RoomSorts.All)
    {
        RuleFor(x => x.Status).Must(ActiveFilter.IsValid).WithMessage(ActiveFilter.Message);
        RuleFor(x => x.From).Must((q, from) => from.HasValue == q.To.HasValue)
            .WithMessage("Send both from and to, or neither.");
        RuleFor(x => x.To).Must((q, to) => !q.From.HasValue || !to.HasValue || q.From <= to)
            .WithMessage("to must be on or after from.");
        RuleFor(x => x.Available).Must((q, available) => available != true || q.From.HasValue)
            .WithMessage("available=true needs from and to.");
    }
}

/// <summary>D-102: status cua danh sach Building/Room. Mac dinh Active.</summary>
public static class ActiveFilter
{
    public const string Active = "Active", Inactive = "Inactive", All = "All";
    private static readonly string[] Names = [Active, Inactive, All];

    public static string? Parse(string? value) =>
        Names.FirstOrDefault(n => n.Equals(value, StringComparison.OrdinalIgnoreCase));

    /// <summary>Null hoac rong = mac dinh Active.</summary>
    public static string Canonical(string? value) => string.IsNullOrWhiteSpace(value) ? Active : Parse(value) ?? Active;

    public static bool IsValid(string? value) => string.IsNullOrWhiteSpace(value) || Parse(value) is not null;
    public const string Message = "Status must be Active, Inactive or All.";
}

public static class BuildingSorts
{
    public const string Code = "code", Name = "name", CreatedAt = "createdAt";
    public static readonly string[] All = [Code, Name, CreatedAt];
}

public static class RoomSorts
{
    public const string RoomNumber = "roomNumber", Building = "building", Floor = "floor",
        Capacity = "capacity", MonthlyRentPerPerson = "monthlyRentPerPerson";
    public static readonly string[] All = [RoomNumber, Building, Floor, Capacity, MonthlyRentPerPerson];
}

public class CreateBuildingRequestValidator : AbstractValidator<CreateBuildingRequest>
{
    public CreateBuildingRequestValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(20).Matches(HousingFormats.CodePattern).WithMessage(HousingFormats.CodeMessage);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Address).MaximumLength(500);
    }
}

public class UpdateBuildingRequestValidator : AbstractValidator<UpdateBuildingRequest>
{
    public UpdateBuildingRequestValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(20).Matches(HousingFormats.CodePattern).WithMessage(HousingFormats.CodeMessage);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Address).MaximumLength(500);
    }
}

/// <summary>Capacity &gt;= 1 la BR-01 (sai du lieu dau vao -> 400).</summary>
internal static class RoomRules
{
    public static void Apply<T>(AbstractValidator<T> v,
        System.Linq.Expressions.Expression<Func<T, string>> roomNumber,
        System.Linq.Expressions.Expression<Func<T, int>> floor,
        System.Linq.Expressions.Expression<Func<T, int>> capacity,
        System.Linq.Expressions.Expression<Func<T, decimal>> rent)
    {
        v.RuleFor(roomNumber).NotEmpty().MaximumLength(20).Matches(HousingFormats.CodePattern).WithMessage(HousingFormats.CodeMessage);
        v.RuleFor(floor).InclusiveBetween(0, 100);
        v.RuleFor(capacity).InclusiveBetween(1, HousingFormats.MaxCapacity)
            .WithMessage($"BR-01: Capacity phai tu 1 den {HousingFormats.MaxCapacity}.");
        v.RuleFor(rent).GreaterThan(0).LessThanOrEqualTo(HousingFormats.MaxRent)
            .Must(r => r == decimal.Truncate(r)).WithMessage("MonthlyRentPerPerson la so nguyen VND.");
    }
}

public class CreateRoomRequestValidator : AbstractValidator<CreateRoomRequest>
{
    public CreateRoomRequestValidator()
    {
        RuleFor(x => x.BuildingId).GreaterThan(0);
        RoomRules.Apply(this, x => x.RoomNumber, x => x.Floor, x => x.Capacity, x => x.MonthlyRentPerPerson);
    }
}

public class UpdateRoomRequestValidator : AbstractValidator<UpdateRoomRequest>
{
    public UpdateRoomRequestValidator() =>
        RoomRules.Apply(this, x => x.RoomNumber, x => x.Floor, x => x.Capacity, x => x.MonthlyRentPerPerson);
}
