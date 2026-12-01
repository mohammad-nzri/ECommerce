using ECommerce.Domain.Settings;
using FluentValidation;

namespace ECommerce.Application.Validators;

public sealed class StoreSettingsValidator : AbstractValidator<StoreSettings>
{
    public StoreSettingsValidator()
    {
        RuleFor(x => x.StoreName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.StoreUrl).NotEmpty().Must(u => Uri.TryCreate(u, UriKind.Absolute, out _))
            .WithMessage("Store URL must be an absolute URL.");
        RuleFor(x => x.SupportEmail).NotEmpty().EmailAddress();
        RuleFor(x => x.Currency).NotEmpty().Length(3).Matches("^[A-Z]{3}$").WithMessage("Use a three-letter ISO 4217 code.");
        RuleFor(x => x.TimeZoneId).NotEmpty();
    }
}

public sealed class CatalogSettingsValidator : AbstractValidator<CatalogSettings>
{
    public CatalogSettingsValidator()
    {
        RuleFor(x => x.MaxPageSize).InclusiveBetween(1, 1000);
        RuleFor(x => x.DefaultPageSize).InclusiveBetween(1, 1000).LessThanOrEqualTo(x => x.MaxPageSize);
        RuleFor(x => x.ProductCacheMinutes).InclusiveBetween(0, 1440);
    }
}

public sealed class OrderSettingsValidator : AbstractValidator<OrderSettings>
{
    public OrderSettingsValidator()
    {
        RuleFor(x => x.MinimumOrderTotal).GreaterThanOrEqualTo(0);
        RuleFor(x => x.MaxQuantityPerItem).InclusiveBetween(1, ECommerce.Domain.Entities.CartItem.MaxQuantity);
        RuleFor(x => x.ShippingFlatRate).GreaterThanOrEqualTo(0);
        RuleFor(x => x.FreeShippingThreshold).GreaterThanOrEqualTo(0);
        RuleFor(x => x.CustomerCancellationWindowHours).InclusiveBetween(0, 24 * 30);
        RuleFor(x => x.OrderNumberPrefix).NotEmpty().MaximumLength(6).Matches("^[A-Z]+$")
            .WithMessage("Prefix may only contain uppercase letters.");
    }
}

public sealed class SecuritySettingsValidator : AbstractValidator<SecuritySettings>
{
    public SecuritySettingsValidator()
    {
        RuleFor(x => x.PasswordMinLength).InclusiveBetween(6, 128);
        RuleFor(x => x.MaxFailedLoginAttempts).InclusiveBetween(1, 100);
        RuleFor(x => x.LockoutMinutes).InclusiveBetween(1, 24 * 60);
        RuleFor(x => x.RefreshTokenLifetimeDays).InclusiveBetween(1, 365);
    }
}
