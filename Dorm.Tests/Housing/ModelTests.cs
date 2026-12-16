using Dorm.Infrastructure.Modules.Housing.Entities;
using Dorm.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace Dorm.Tests.Housing;

public class ModelTests
{
    private static AppDbContext NewContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql("Host=localhost;Database=model_only").Options);

    [Fact]
    public void Model_builds_with_all_m1_entities()
    {
        using var db = NewContext();
        var names = db.Model.GetEntityTypes().Select(e => e.ClrType.Name).ToList();
        names.Should().Contain(["Building", "Room", "RoomFurniture", "Resident", "Contract", "AppUser", "AppRole"]);
    }

    [Theory]
    [InlineData(typeof(Building), new[] { "Code" })]
    [InlineData(typeof(Room), new[] { "BuildingId", "RoomNumber" })]
    [InlineData(typeof(Resident), new[] { "StudentCode" })]
    [InlineData(typeof(Resident), new[] { "UserId" })]
    [InlineData(typeof(Resident), new[] { "Email" })]
    public void Unique_indexes_exist(Type entity, string[] columns)
    {
        using var db = NewContext();
        db.Model.FindEntityType(entity)!.GetIndexes()
            .Should().Contain(i => i.IsUnique && i.Properties.Select(p => p.Name).SequenceEqual(columns));
    }

    [Fact]
    public void Enums_are_stored_as_strings_and_no_occupied_or_expired_state()
    {
        using var db = NewContext();
        db.Model.FindEntityType(typeof(RoomFurniture))!.FindProperty(nameof(RoomFurniture.Status))!
            .GetProviderClrType().Should().Be(typeof(string));
        Enum.GetNames<FurnitureStatus>().Should().BeEquivalentTo("Available", "Broken");
        Enum.GetNames<ContractStatus>().Should().BeEquivalentTo("Active", "Terminated");
    }

    [Fact]
    public void Money_is_numeric_18_0_and_all_foreign_keys_are_restrict()
    {
        using var db = NewContext();
        db.Model.FindEntityType(typeof(Room))!.FindProperty(nameof(Room.MonthlyRentPerPerson))!
            .GetColumnType().Should().Be("numeric(18,0)");
        db.Model.FindEntityType(typeof(Contract))!.FindProperty(nameof(Contract.MonthlyRent))!
            .GetColumnType().Should().Be("numeric(18,0)");

        var housing = new[] { typeof(Room), typeof(Resident), typeof(Contract) };
        foreach (var fk in housing.SelectMany(t => db.Model.FindEntityType(t)!.GetForeignKeys()))
            fk.DeleteBehavior.Should().Be(DeleteBehavior.Restrict);

        // Noi that la du lieu con cua Room (D-100): xoa phong xoa luon noi that.
        db.Model.FindEntityType(typeof(RoomFurniture))!.GetForeignKeys().Single().DeleteBehavior.Should().Be(DeleteBehavior.Cascade);
    }
}
