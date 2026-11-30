using ECommerce.Application.DTOs.Auth;
using ECommerce.Domain.Entities;

namespace ECommerce.Application.Mappings;

public static class AuthMappings
{
    public static UserDto ToDto(this User user) => new()
    {
        Id = user.Id,
        Email = user.Email,
        FullName = user.FullName,
        Role = user.Role,
        CreatedOnUtc = user.CreatedOnUtc,
        LastLoginUtc = user.LastLoginUtc
    };
}
