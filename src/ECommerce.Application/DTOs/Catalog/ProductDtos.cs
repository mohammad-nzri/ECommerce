namespace ECommerce.Application.DTOs.Catalog;

public sealed record ProductPictureDto
{
    /// <example>https://picsum.photos/seed/keyboard/600/600</example>
    public string Url { get; init; } = string.Empty;

    public string? AltText { get; init; }

    public int DisplayOrder { get; init; }
}

public sealed record ProductSummaryDto
{
    public required string Id { get; init; }

    /// <example>Mechanical Keyboard K2</example>
    public required string Name { get; init; }

    public required string Slug { get; init; }

    /// <example>EL-KB-002</example>
    public required string Sku { get; init; }

    public string? ShortDescription { get; init; }

    /// <example>89.90</example>
    public decimal Price { get; init; }

    public decimal? OldPrice { get; init; }

    public required string CategoryId { get; init; }

    public string? CategoryName { get; init; }

    public bool InStock { get; init; }

    public int StockQuantity { get; init; }

    public string? PictureUrl { get; init; }
}

public sealed record ProductDto
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required string Slug { get; init; }

    public required string Sku { get; init; }

    public string? ShortDescription { get; init; }

    public string? FullDescription { get; init; }

    public decimal Price { get; init; }

    public decimal? OldPrice { get; init; }

    public required string CategoryId { get; init; }

    public string? CategoryName { get; init; }

    public int StockQuantity { get; init; }

    public int LowStockThreshold { get; init; }

    public bool InStock { get; init; }

    public bool Published { get; init; }

    public IReadOnlyList<ProductPictureDto> Pictures { get; init; } = [];

    public IReadOnlyList<string> Tags { get; init; } = [];

    public string? MetaTitle { get; init; }

    public string? MetaDescription { get; init; }

    public string? MetaKeywords { get; init; }

    public DateTime CreatedOnUtc { get; init; }

    public DateTime? UpdatedOnUtc { get; init; }
}

public sealed record ProductRequest
{
    /// <example>Mechanical Keyboard K2</example>
    public string Name { get; init; } = string.Empty;

    /// <example>mechanical-keyboard-k2</example>
    public string? Slug { get; init; }

    /// <example>EL-KB-002</example>
    public string Sku { get; init; } = string.Empty;

    /// <example>Compact 75% layout with hot-swappable switches.</example>
    public string? ShortDescription { get; init; }

    public string? FullDescription { get; init; }

    /// <example>66f1c2a9e4b0a1b2c3d4e5f6</example>
    public string CategoryId { get; init; } = string.Empty;

    /// <example>89.90</example>
    public decimal Price { get; init; }

    /// <example>99.90</example>
    public decimal? OldPrice { get; init; }

    /// <summary>
    /// Initial stock level. Only used when the product is created; updates ignore it so they cannot
    /// overwrite units reserved by orders. Change stock with POST /api/products/{id}/stock-adjustments.
    /// </summary>
    /// <example>25</example>
    public int StockQuantity { get; init; }

    /// <example>5</example>
    public int LowStockThreshold { get; init; } = 5;

    public bool Published { get; init; } = true;

    public List<ProductPictureDto> Pictures { get; init; } = [];

    public List<string> Tags { get; init; } = [];

    public string? MetaTitle { get; init; }

    public string? MetaDescription { get; init; }

    public string? MetaKeywords { get; init; }
}

public sealed record ProductListQuery
{
    /// <summary>
    /// Case-insensitive match on name, SKU or short description.
    /// </summary>
    /// <example>keyboard</example>
    public string? Search { get; init; }

    public string? CategoryId { get; init; }

    public decimal? MinPrice { get; init; }

    public decimal? MaxPrice { get; init; }

    public bool InStock { get; init; }

    /// <summary>
    /// One of: name, price, newest, stock.
    /// </summary>
    /// <example>price</example>
    public string? SortBy { get; init; }

    /// <summary>
    /// asc or desc.
    /// </summary>
    /// <example>asc</example>
    public string? SortDirection { get; init; }

    /// <example>1</example>
    public int Page { get; init; } = 1;

    /// <summary>
    /// Defaults to the catalog setting when omitted. Capped by the catalog's maximum page size.
    /// </summary>
    /// <example>12</example>
    public int? PageSize { get; init; }

    /// <summary>
    /// Only honoured for callers allowed to manage the catalog.
    /// </summary>
    public bool IncludeUnpublished { get; init; }
}

/// <summary>
/// A relative change to a product's stock level, e.g. +20 for a delivery or -2 for damaged goods.
/// </summary>
public sealed record StockAdjustmentRequest
{
    /// <summary>Units to add (positive) or remove (negative). Must not be zero.</summary>
    public int Delta { get; init; }

    /// <summary>Optional note, e.g. "Delivery 2026-12-01", written to the log.</summary>
    public string? Reason { get; init; }
}
