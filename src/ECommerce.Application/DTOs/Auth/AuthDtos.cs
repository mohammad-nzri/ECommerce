using ECommerce.Domain.Enums;

namespace ECommerce.Application.DTOs.Auth;

public sealed record RegisterRequest
{
    /// <example>jane.doe@example.com</example>
    public string Email { get; init; } = string.Empty;

    /// <example>Str0ngPassw0rd</example>
    public string Password { get; init; } = string.Empty;

    /// <example>Jane Doe</example>
    public string FullName { get; init; } = string.Empty;
}

public sealed record LoginRequest
{
    /// <example>jane.doe@example.com</example>
    public string Email { get; init; } = string.Empty;

    /// <example>Str0ngPassw0rd</example>
    public string Password { get; init; } = string.Empty;
}

public sealed record RefreshTokenRequest
{
    /// <example>q8XWm1kq0q2Yv1Hn7c3E6Z0lJ8s4fUuK2rX9bPpQe5w</example>
    public string RefreshToken { get; init; } = string.Empty;
}

public sealed record UserDto
{
    /// <example>66f1c2a9e4b0a1b2c3d4e5f6</example>
    public required string Id { get; init; }

    /// <example>jane.doe@example.com</example>
    public required string Email { get; init; }

    /// <example>Jane Doe</example>
    public required string FullName { get; init; }

    /// <example>Customer</example>
    public UserRole Role { get; init; }

    public DateTime CreatedOnUtc { get; init; }

    public DateTime? LastLoginUtc { get; init; }
}

public sealed record AuthResponse
{
    public required string AccessToken { get; init; }

    public DateTime AccessTokenExpiresAtUtc { get; init; }

    public required string RefreshToken { get; init; }

    public DateTime RefreshTokenExpiresAtUtc { get; init; }

    /// <example>Bearer</example>
    public string TokenType { get; init; } = "Bearer";

    public required UserDto User { get; init; }
}
