using System.ComponentModel.DataAnnotations;
using ECommerce.Application.DTOs.Catalog;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace ECommerce.Admin.Areas.Admin.Models;

public sealed class ProductModel
{
    public string? Id { get; set; }

    public string Name { get; set; } = string.Empty;

    [Display(Name = "Short description")]
    public string? ShortDescription { get; set; }

    [Display(Name = "Full description")]
    public string? FullDescription { get; set; }

    [Display(Name = "Category")]
    public string CategoryId { get; set; } = string.Empty;

    public decimal Price { get; set; }

    [Display(Name = "Old price", Description = "Shown struck through when the product is on sale.")]
    public decimal? OldPrice { get; set; }

    public bool Published { get; set; } = true;

    [Display(Name = "Tags", Description = "Comma separated.")]
    public string? TagsText { get; set; }

    [Display(Name = "SKU")]
    public string Sku { get; set; } = string.Empty;

    [Display(Name = "Stock quantity")]
    public int StockQuantity { get; set; }

    [Display(Name = "Low stock threshold", Description = "The dashboard lists the product once stock drops to this level.")]
    public int LowStockThreshold { get; set; } = 5;

    public List<ProductPictureDto> Pictures { get; set; } = [];

    [Display(Description = "Leave empty to generate it from the name.")]
    public string? Slug { get; set; }

    [Display(Name = "Meta title")]
    public string? MetaTitle { get; set; }

    [Display(Name = "Meta description")]
    public string? MetaDescription { get; set; }

    [Display(Name = "Meta keywords")]
    public string? MetaKeywords { get; set; }

    public DateTime? CreatedOnUtc { get; set; }

    public DateTime? UpdatedOnUtc { get; set; }

    public List<SelectListItem> AvailableCategories { get; set; } = [];

    public static ProductModel From(ProductDto dto) => new()
    {
        Id = dto.Id,
        Name = dto.Name,
        ShortDescription = dto.ShortDescription,
        FullDescription = dto.FullDescription,
        CategoryId = dto.CategoryId,
        Price = dto.Price,
        OldPrice = dto.OldPrice,
        Published = dto.Published,
        TagsText = string.Join(", ", dto.Tags),
        Sku = dto.Sku,
        StockQuantity = dto.StockQuantity,
        LowStockThreshold = dto.LowStockThreshold,
        Pictures = dto.Pictures.ToList(),
        Slug = dto.Slug,
        MetaTitle = dto.MetaTitle,
        MetaDescription = dto.MetaDescription,
        MetaKeywords = dto.MetaKeywords,
        CreatedOnUtc = dto.CreatedOnUtc,
        UpdatedOnUtc = dto.UpdatedOnUtc
    };

    public ProductRequest ToRequest() => new()
    {
        Name = Name,
        Slug = Slug,
        Sku = Sku,
        ShortDescription = ShortDescription,
        FullDescription = FullDescription,
        CategoryId = CategoryId,
        Price = Price,
        OldPrice = OldPrice,
        StockQuantity = StockQuantity,
        LowStockThreshold = LowStockThreshold,
        Published = Published,
        Pictures = Pictures.Where(p => !string.IsNullOrWhiteSpace(p.Url)).ToList(),
        Tags = (TagsText ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList(),
        MetaTitle = MetaTitle,
        MetaDescription = MetaDescription,
        MetaKeywords = MetaKeywords
    };
}
