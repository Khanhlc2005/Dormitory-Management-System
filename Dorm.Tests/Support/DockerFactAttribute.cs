using System.Diagnostics;

namespace Dorm.Tests.Support;

/// <summary>Bo qua test can Docker khi may local khong co Docker. Tren CI (bien CI=true) thi luon chay.</summary>
public sealed class DockerFactAttribute : FactAttribute
{
    public DockerFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("CI") == "true") return;
        if (!IsDockerUp()) Skip = "Docker khong kha dung tren may nay.";
    }

    internal static bool IsDockerUp()
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo("docker", "info")
            {
                RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false,
            });
            if (p is null) return false;
            p.WaitForExit(15000);
            return p.HasExited && p.ExitCode == 0;
        }
        catch { return false; }
    }
}

public sealed class DockerTheoryAttribute : TheoryAttribute
{
    public DockerTheoryAttribute()
    {
        if (Environment.GetEnvironmentVariable("CI") == "true") return;
        if (!DockerFactAttribute.IsDockerUp()) Skip = "Docker khong kha dung tren may nay.";
    }
}
