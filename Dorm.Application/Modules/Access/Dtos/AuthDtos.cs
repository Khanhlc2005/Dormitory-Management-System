namespace Dorm.Application.Modules.Access.Dtos;

public record RegisterRequest(
    string StudentCode, string FullName, DateOnly DateOfBirth,
    string Phone, string Email, string Password);

public record LoginRequest(string Email, string Password);

public record UserInfoDto(
    int Id, string FullName, string Email, string Role,
    int? ResidentId, string? ResidentStatus);

public record LoginResponse(string Token, DateTime ExpiresAt, UserInfoDto User);
