using ECommerce.Domain.Enums;

namespace ECommerce.Application.Interfaces.Security;

/// <summary>
/// The caller of the current request.
/// </summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    string? UserId { get; }

    string? Email { get; }

    UserRole? Role { get; }

    string? IpAddress { get; }

    string RequireUserId() => UserId ?? throw new InvalidOperationException("The request is not authenticated.");
}
