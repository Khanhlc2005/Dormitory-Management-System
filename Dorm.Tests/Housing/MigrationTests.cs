using Dorm.Tests.Support;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace Dorm.Tests.Housing;

public class MigrationTests(PostgresFixture pg) : IClassFixture<PostgresFixture>
{
    [DockerFact]
    public async Task Migrations_apply_on_empty_postgres_and_model_is_in_sync()
    {
        await using var db = pg.NewContext();
        await db.Database.MigrateAsync();

        (await db.Database.GetPendingMigrationsAsync()).Should().BeEmpty();
        (await db.Buildings.CountAsync()).Should().Be(0);
        (await db.Residents.CountAsync()).Should().Be(0);
    }
}
