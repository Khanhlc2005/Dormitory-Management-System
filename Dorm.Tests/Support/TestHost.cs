using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Dorm.Tests.Support;

public static class TestHost
{
    public static string RandomJwtKey() =>
        Convert.ToHexString(Guid.NewGuid().ToByteArray()) + Convert.ToHexString(Guid.NewGuid().ToByteArray());

    /// <summary>UseSetting (khong phai ConfigureAppConfiguration) vi Program doc cau hinh ngay luc build.</summary>
    public static WebApplicationFactory<Program> Create(IDictionary<string, string?> settings) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            // Khong phai Development: test khong doc user-secrets cua may dang chay.
            b.UseEnvironment("Testing");
            foreach (var (k, v) in settings) b.UseSetting(k, v);
        });
}
