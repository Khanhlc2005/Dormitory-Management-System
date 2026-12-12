using Dorm.Application.Modules.Housing._Temp;
using Dorm.Application.Modules.Housing.Dtos;
using Dorm.Infrastructure.Modules.Housing.Entities;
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
public abstract class ListQueryValidator<T> : AbstractValidator<T> where T : ListQuery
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

public class BuildingListQueryValidator() : ListQueryValidator<BuildingListQuery>(BuildingSorts.All)
{
}

public class RoomListQueryValidator() : ListQueryValidator<RoomListQuery>(RoomSorts.All)
{
}

public static class BuildingSorts
{
    public const string Code = "code", Name = "name", CreatedAt = "createdAt";
    public static readonly string[] All = [Code, Name, CreatedAt];
}

public static class RoomSorts
{
    public const string RoomNumber = "roomNumber", Building = "building", Floor = "floor",
        Capacity = "capacity", MonthlyRentPerBed = "monthlyRentPerBed";
    public static readonly string[] All = [RoomNumber, Building, Floor, Capacity, MonthlyRentPerBed];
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
            .Must(r => r == decimal.Truncate(r)).WithMessage("MonthlyRentPerBed la so nguyen VND.");
    }
}

public class CreateRoomRequestValidator : AbstractValidator<CreateRoomRequest>
{
    public CreateRoomRequestValidator()
    {
        RuleFor(x => x.BuildingId).GreaterThan(0);
        RoomRules.Apply(this, x => x.RoomNumber, x => x.Floor, x => x.Capacity, x => x.MonthlyRentPerBed);
    }
}

public class UpdateRoomRequestValidator : AbstractValidator<UpdateRoomRequest>
{
    public UpdateRoomRequestValidator() =>
        RoomRules.Apply(this, x => x.RoomNumber, x => x.Floor, x => x.Capacity, x => x.MonthlyRentPerBed);
}

public class CreateBedRequestValidator : AbstractValidator<CreateBedRequest>
{
    public CreateBedRequestValidator() =>
        RuleFor(x => x.BedCode).NotEmpty().MaximumLength(20).Matches(HousingFormats.CodePattern).WithMessage(HousingFormats.CodeMessage);
}

public class UpdateBedRequestValidator : AbstractValidator<UpdateBedRequest>
{
    public UpdateBedRequestValidator()
    {
        RuleFor(x => x.BedCode).NotEmpty().MaximumLength(20).Matches(HousingFormats.CodePattern).WithMessage(HousingFormats.CodeMessage);
        RuleFor(x => x.Status).Must(BedStatusNames.IsValid).WithMessage("Status chi nhan Available hoac Maintenance.");
    }
}

public class BedListQueryValidator : AbstractValidator<BedListQuery>
{
    public BedListQueryValidator()
    {
        RuleFor(x => x.From).Must((q, from) => from.HasValue == q.To.HasValue)
            .WithMessage("Phai truyen ca from va to, hoac bo ca hai.");
        RuleFor(x => x.To).Must((q, to) => !q.From.HasValue || !to.HasValue || q.From <= to)
            .WithMessage("to phai >= from.");
    }
}

/// <summary>So ten enum (khong phan biet hoa thuong), khong dung Enum.TryParse vi no nhan ca so ("1").</summary>
public static class BedStatusNames
{
    public static bool IsValid(string? value) =>
        value is not null && Enum.GetNames<BedStatus>().Contains(value, StringComparer.OrdinalIgnoreCase);

    public static BedStatus Parse(string value) =>
        Enum.GetValues<BedStatus>().Single(s => s.ToString().Equals(value, StringComparison.OrdinalIgnoreCase));
}
