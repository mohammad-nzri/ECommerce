using ECommerce.Application.DTOs.Catalog;
using ECommerce.Domain.Entities;

namespace ECommerce.Application.Mappings;

public static class CatalogMappings
{
    public static CategoryDto ToDto(this Category category) => new()
    {
        Id = category.Id,
        Name = category.Name,
        Slug = category.Slug,
        Description = category.Description,
        ParentCategoryId = category.ParentCategoryId,
        DisplayOrder = category.DisplayOrder,
        Published = category.Published,
        MetaTitle = category.MetaTitle,
        MetaDescription = category.MetaDescription
    };

    public static void Apply(this Category category, CategoryRequest request, string slug)
    {
        category.Name = request.Name.Trim();
        category.Slug = slug;
        category.Description = request.Description?.Trim();
        category.ParentCategoryId = string.IsNullOrWhiteSpace(request.ParentCategoryId) ? null : request.ParentCategoryId;
        category.DisplayOrder = request.DisplayOrder;
        category.Published = request.Published;
        category.MetaTitle = request.MetaTitle?.Trim();
        category.MetaDescription = request.MetaDescription?.Trim();
    }

    public static ProductSummaryDto ToSummaryDto(this Product product, string? categoryName) => new()
    {
        Id = product.Id,
        Name = product.Name,
        Slug = product.Slug,
        Sku = product.Sku,
        ShortDescription = product.ShortDescription,
        Price = product.Price,
        OldPrice = product.OldPrice,
        CategoryId = product.CategoryId,
        CategoryName = categoryName,
        InStock = product.InStock,
        StockQuantity = product.StockQuantity,
        PictureUrl = product.Pictures.OrderBy(p => p.DisplayOrder).FirstOrDefault()?.Url
    };

    public static ProductDto ToDto(this Product product, string? categoryName) => new()
    {
        Id = product.Id,
        Name = product.Name,
        Slug = product.Slug,
        Sku = product.Sku,
        ShortDescription = product.ShortDescription,
        FullDescription = product.FullDescription,
        Price = product.Price,
        OldPrice = product.OldPrice,
        CategoryId = product.CategoryId,
        CategoryName = categoryName,
        StockQuantity = product.StockQuantity,
        LowStockThreshold = product.LowStockThreshold,
        InStock = product.InStock,
        Published = product.Published,
        Pictures = product.Pictures
            .OrderBy(p => p.DisplayOrder)
            .Select(p => new ProductPictureDto { Url = p.Url, AltText = p.AltText, DisplayOrder = p.DisplayOrder })
            .ToList(),
        Tags = product.Tags,
        MetaTitle = product.MetaTitle,
        MetaDescription = product.MetaDescription,
        MetaKeywords = product.MetaKeywords,
        CreatedOnUtc = product.CreatedOnUtc,
        UpdatedOnUtc = product.UpdatedOnUtc
    };

    public static void Apply(this Product product, ProductRequest request, string slug)
    {
        product.Name = request.Name.Trim();
        product.Slug = slug;
        product.Sku = request.Sku.Trim().ToUpperInvariant();
        product.ShortDescription = request.ShortDescription?.Trim();
        product.FullDescription = request.FullDescription;
        product.CategoryId = request.CategoryId;
        product.Price = request.Price;
        product.OldPrice = request.OldPrice;
        product.StockQuantity = request.StockQuantity;
        product.LowStockThreshold = request.LowStockThreshold;
        product.Published = request.Published;
        product.Pictures = request.Pictures
            .Where(p => !string.IsNullOrWhiteSpace(p.Url))
            .Select(p => new ProductPicture { Url = p.Url.Trim(), AltText = p.AltText?.Trim(), DisplayOrder = p.DisplayOrder })
            .ToList();
        product.Tags = request.Tags
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Select(t => t.Trim().ToLowerInvariant())
            .Distinct()
            .ToList();
        product.MetaTitle = request.MetaTitle?.Trim();
        product.MetaDescription = request.MetaDescription?.Trim();
        product.MetaKeywords = request.MetaKeywords?.Trim();
    }
}
