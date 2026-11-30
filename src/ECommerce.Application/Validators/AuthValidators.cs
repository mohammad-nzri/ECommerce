using ECommerce.Application.DTOs.Auth;
using ECommerce.Application.Interfaces.Configuration;
using ECommerce.Domain.Settings;
using FluentValidation;

namespace ECommerce.Application.Validators;

public sealed class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator(ISettingService settingService)
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Password).NotEmpty().MaximumLength(128);

        RuleFor(x => x.Password)
            .CustomAsync(async (password, context, cancellationToken) =>
            {
                if (string.IsNullOrEmpty(password))
                    return;

                var policy = await settingService.LoadAsync<SecuritySettings>(cancellationToken);
                foreach (var error in PasswordPolicy.Check(password, policy))
                    context.AddFailure(nameof(RegisterRequest.Password), error);
            });
    }
}

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password).NotEmpty();
    }
}

public sealed class RefreshTokenRequestValidator : AbstractValidator<RefreshTokenRequest>
{
    public RefreshTokenRequestValidator()
    {
        RuleFor(x => x.RefreshToken).NotEmpty().MaximumLength(512);
    }
}

public static class PasswordPolicy
{
    public static IEnumerable<string> Check(string password, SecuritySettings policy)
    {
        if (password.Length < policy.PasswordMinLength)
            yield return $"Password must be at least {policy.PasswordMinLength} characters long.";
        if (policy.PasswordRequireDigit && !password.Any(char.IsDigit))
            yield return "Password must contain at least one digit.";
        if (policy.PasswordRequireUppercase && !password.Any(char.IsUpper))
            yield return "Password must contain at least one uppercase letter.";
        if (policy.PasswordRequireNonAlphanumeric && password.All(char.IsLetterOrDigit))
            yield return "Password must contain at least one symbol.";
    }
}
