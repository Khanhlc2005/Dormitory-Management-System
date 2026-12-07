using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace Dorm.Infrastructure.Persistence;

/// <summary>Chi dung cho `dotnet ef`. Chuoi ket noi lay tu user-secrets (Dorm.Api) hoac bien moi truong.</summary>
public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public const string ApiUserSecretsId = "dorm-api-7f3c2a10-5b1e-4c8a-9d52-0e6a1b9c4d33";

    public AppDbContext CreateDbContext(string[] args)
    {
        var config = new ConfigurationBuilder()
            .AddUserSecrets(ApiUserSecretsId)
            .AddEnvironmentVariables()
            .Build();
        var cs = config.GetConnectionString("Default")
            ?? throw new InvalidOperationException(
                "Thieu ConnectionStrings:Default. Dat bang: dotnet user-secrets set \"ConnectionStrings:Default\" \"...\" --project Dorm.Api");
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(cs).Options;
        return new AppDbContext(options);
    }
}
