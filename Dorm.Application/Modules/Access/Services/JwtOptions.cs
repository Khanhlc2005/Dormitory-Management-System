namespace Dorm.Application.Modules.Access.Services;

public class JwtOptions
{
    public const string Section = "Jwt";
    public string Issuer { get; set; } = string.Empty;
    public string Audience { get; set; } = string.Empty;
    /// <summary>Chi dat qua user-secrets / bien moi truong, toi thieu 32 ky tu.</summary>
    public string Key { get; set; } = string.Empty;
    public int ExpiryMinutes { get; set; } = 120;
}
