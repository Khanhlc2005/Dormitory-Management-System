using Dorm.Application.Modules.Housing.Dtos;
using Dorm.Application.Modules.Housing.Validators;
using FluentAssertions;

namespace Dorm.Tests.Housing;

public class HousingValidatorTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void BR01_CreateRoom_CapacityBelowOne_IsInvalid(int capacity)
    {
        var result = new CreateRoomRequestValidator().Validate(new CreateRoomRequest(1, "A101", 1, capacity, 1_200_000));
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateRoomRequest.Capacity) && e.ErrorMessage.StartsWith("BR-01"));
    }

    [Fact]
    public void CreateRoom_valid_request_passes() =>
        new CreateRoomRequestValidator().Validate(new CreateRoomRequest(1, "A101", 1, 4, 1_200_000)).IsValid.Should().BeTrue();

    [Theory]
    [InlineData(0)]
    [InlineData(1_200_000.5)]
    public void Rent_must_be_positive_whole_vnd(double rent) =>
        new UpdateRoomRequestValidator().Validate(new UpdateRoomRequest("A101", 1, 4, (decimal)rent, true)).IsValid.Should().BeFalse();

    [Theory]
    [InlineData("a101")]
    [InlineData("A 101")]
    [InlineData("-A")]
    [InlineData("")]
    public void Codes_must_be_uppercase_letters_digits_dash(string code) =>
        new CreateBedRequestValidator().Validate(new CreateBedRequest(code)).IsValid.Should().BeFalse();

    [Theory]
    [InlineData("Maintenance", true)]
    [InlineData("available", true)]
    [InlineData("Occupied", false)] // khong co trang thai Occupied (BR-06)
    [InlineData("1", false)]
    public void Bed_status_accepts_enum_names_only(string status, bool valid) =>
        new UpdateBedRequestValidator().Validate(new UpdateBedRequest("A101-1", status)).IsValid.Should().Be(valid);

    [Theory]
    [InlineData("code", "asc", true)]
    [InlineData("Name", "DESC", true)]
    [InlineData("Id; DROP TABLE", "asc", false)] // whitelist: khong nhan ten cot tuy y
    [InlineData("address", "asc", false)]
    [InlineData("code", "sideways", false)]
    public void List_sort_is_whitelisted(string sort, string order, bool valid) =>
        new BuildingListQueryValidator().Validate(new BuildingListQuery { Sort = sort, Order = order }).IsValid.Should().Be(valid);

    [Fact]
    public void Bed_list_needs_both_from_and_to_in_order()
    {
        var v = new BedListQueryValidator();
        v.Validate(new BedListQuery()).IsValid.Should().BeTrue();
        v.Validate(new BedListQuery { From = new(2026, 12, 1) }).IsValid.Should().BeFalse();
        v.Validate(new BedListQuery { From = new(2026, 12, 2), To = new(2026, 12, 1) }).IsValid.Should().BeFalse();
        v.Validate(new BedListQuery { From = new(2026, 12, 1), To = new(2026, 12, 1) }).IsValid.Should().BeTrue();
    }
}
