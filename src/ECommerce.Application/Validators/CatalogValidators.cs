using ECommerce.Application.DTOs.Catalog;
using ECommerce.SharedKernel.Paging;
using FluentValidation;

namespace ECommerce.Application.Validators;

public sealed class CategoryRequestValidator : AbstractValidator<CategoryRequest>
{
    public CategoryRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Slug).MaximumLength(120).Matches(SlugRules.Pattern).When(x => !string.IsNullOrWhiteSpace(x.Slug))
            .WithMessage(SlugRules.Message);
        RuleFor(x => x.Description).MaximumLength(1000);
        RuleFor(x => x.DisplayOrder).GreaterThanOrEqualTo(0);
        RuleFor(x => x.MetaTitle).MaximumLength(200);
        RuleFor(x => x.MetaDescription).MaximumLength(400);
    }
}

public sealed class ProductRequestValidator : AbstractValidator<ProductRequest>
{
    /// <summary>
    /// Pictures end up in &lt;img src&gt; on storefronts, so only web URLs and site-relative paths are
    /// accepted: no javascript:, data: or protocol-relative (//host) URLs.
    /// </summary>
    internal static bool IsSafePictureUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return false;

        url = url.Trim();
        if (url.StartsWith('/'))
            return url.Length == 1 || (url[1] != '/' && url[1] != '\\');

        return Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);
    }

    public ProductRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Sku).NotEmpty().MaximumLength(64).Matches("^[A-Za-z0-9-_]+$")
            .WithMessage("SKU may only contain letters, digits, '-' and '_'.");
        RuleFor(x => x.Slug).MaximumLength(220).Matches(SlugRules.Pattern).When(x => !string.IsNullOrWhiteSpace(x.Slug))
            .WithMessage(SlugRules.Message);
        RuleFor(x => x.CategoryId).NotEmpty();
        RuleFor(x => x.Price).GreaterThan(0).PrecisionScale(18, 2, ignoreTrailingZeros: true);
        RuleFor(x => x.OldPrice).GreaterThan(x => x.Price).When(x => x.OldPrice.HasValue)
            .WithMessage("Old price must be greater than the current price.");
        RuleFor(x => x.StockQuantity).GreaterThanOrEqualTo(0);
        RuleFor(x => x.LowStockThreshold).GreaterThanOrEqualTo(0);
        RuleFor(x => x.ShortDescription).MaximumLength(500);
        RuleFor(x => x.Tags).Must(t => t.Count <= 20).WithMessage("A product can have at most 20 tags.");
        RuleForEach(x => x.Pictures).ChildRules(picture =>
        {
            picture.RuleFor(p => p.Url).NotEmpty().MaximumLength(1000)
                .Must(IsSafePictureUrl)
                .WithMessage("Picture URL must be an http(s) URL or a path starting with '/'.");
        });
        RuleFor(x => x.MetaTitle).MaximumLength(200);
        RuleFor(x => x.MetaDescription).MaximumLength(400);
    }
}

public sealed class ProductListQueryValidator : AbstractValidator<ProductListQuery>
{
    private static readonly string[] SortFields = ["name", "price", "newest", "stock"];
    private static readonly string[] SortDirections = ["asc", "desc"];

    public ProductListQueryValidator()
    {
        RuleFor(x => x.Page).InclusiveBetween(1, PagingLimits.MaxPage);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 1000).When(x => x.PageSize.HasValue);
        RuleFor(x => x.Search).MaximumLength(100);
        RuleFor(x => x.MinPrice).GreaterThanOrEqualTo(0).When(x => x.MinPrice.HasValue);
        RuleFor(x => x.MaxPrice).GreaterThanOrEqualTo(x => x.MinPrice ?? 0).When(x => x.MaxPrice.HasValue);
        RuleFor(x => x.SortBy)
            .Must(v => SortFields.Contains(v!, StringComparer.OrdinalIgnoreCase))
            .When(x => !string.IsNullOrEmpty(x.SortBy))
            .WithMessage($"SortBy must be one of: {string.Join(", ", SortFields)}.");
        RuleFor(x => x.SortDirection)
            .Must(v => SortDirections.Contains(v!, StringComparer.OrdinalIgnoreCase))
            .When(x => !string.IsNullOrEmpty(x.SortDirection))
            .WithMessage("SortDirection must be 'asc' or 'desc'.");
    }
}

internal static class SlugRules
{
    public const string Pattern = "^[a-z0-9]+(?:-[a-z0-9]+)*$";
    public const string Message = "Slug may only contain lowercase letters, digits and single hyphens.";
}

public sealed class StockAdjustmentRequestValidator : AbstractValidator<StockAdjustmentRequest>
{
    public StockAdjustmentRequestValidator()
    {
        RuleFor(x => x.Delta).NotEqual(0).InclusiveBetween(-1_000_000, 1_000_000);
        RuleFor(x => x.Reason).MaximumLength(200);
    }
}
