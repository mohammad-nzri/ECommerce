using ECommerce.Domain.Common;

namespace ECommerce.Domain.Settings;

public class SecuritySettings : ISettings
{
    public int PasswordMinLength { get; set; } = 8;

    public bool PasswordRequireDigit { get; set; } = true;

    public bool PasswordRequireUppercase { get; set; } = true;

    public bool PasswordRequireNonAlphanumeric { get; set; }

    public int MaxFailedLoginAttempts { get; set; } = 5;

    public int LockoutMinutes { get; set; } = 15;

    public int RefreshTokenLifetimeDays { get; set; } = 14;

    public bool AllowRegistration { get; set; } = true;
}
