using Dorm.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace Dorm.Tests.Support;

public class PostgresFixture : IAsyncLifetime
{
    private PostgreSqlContainer? _container;
    public string ConnectionString => _container!.GetConnectionString();

    public async Task InitializeAsync()
    {
        if (Environment.GetEnvironmentVariable("CI") != "true" && !DockerFactAttribute.IsDockerUp()) return;
        _container = new PostgreSqlBuilder("postgres:16").Build();
        await _container.StartAsync();
    }

    public async Task DisposeAsync()
    {
        if (_container is not null) await _container.DisposeAsync();
    }

    public AppDbContext NewContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(ConnectionString).Options);
}
