using ECommerce.Domain.Common;

namespace ECommerce.Domain.Entities;

public class Product : BaseEntity
{
    public string Name { get; set; } = string.Empty;

    public string Slug { get; set; } = string.Empty;

    public string Sku { get; set; } = string.Empty;

    public string? ShortDescription { get; set; }

    public string? FullDescription { get; set; }

    public string CategoryId { get; set; } = string.Empty;

    public decimal Price { get; set; }

    /// <summary>
    /// Previous price shown as a strike-through when the product is on sale.
    /// </summary>
    public decimal? OldPrice { get; set; }

    public int StockQuantity { get; set; }

    /// <summary>
    /// Stock level at or below which the product is reported as running low.
    /// </summary>
    public int LowStockThreshold { get; set; } = 5;

    public bool Published { get; set; } = true;

    public List<ProductPicture> Pictures { get; set; } = [];

    public List<string> Tags { get; set; } = [];

    public string? MetaTitle { get; set; }

    public string? MetaDescription { get; set; }

    public string? MetaKeywords { get; set; }

    public bool InStock => StockQuantity > 0;
}
