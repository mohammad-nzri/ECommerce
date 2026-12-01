using ECommerce.Application.DTOs.Catalog;
using ECommerce.Application.Interfaces.Caching;
using ECommerce.Application.Interfaces.Configuration;
using ECommerce.Application.Interfaces.Persistence;
using ECommerce.Application.Mappings;
using ECommerce.Domain.Entities;
using ECommerce.Domain.Events;
using ECommerce.Domain.Exceptions;
using ECommerce.Domain.Settings;
using ECommerce.SharedKernel.Mediator;
using ECommerce.SharedKernel.Paging;
using FluentValidation;
using Microsoft.Extensions.Logging;

namespace ECommerce.Application.Services;

public sealed class ProductService : IProductService
{
    private readonly IProductRepository _products;
    private readonly IRepository<Category> _categories;
    private readonly ICategoryService _categoryService;
    private readonly ISettingService _settingService;
    private readonly ICacheBase _cache;
    private readonly IMediator _mediator;
    private readonly IValidator<ProductRequest> _validator;
    private readonly IValidator<ProductListQuery> _queryValidator;
    private readonly IValidator<StockAdjustmentRequest> _stockValidator;
    private readonly TimeProvider _clock;
    private readonly ILogger<ProductService> _logger;

    public ProductService(
        IProductRepository products,
        IRepository<Category> categories,
        ICategoryService categoryService,
        ISettingService settingService,
        ICacheBase cache,
        IMediator mediator,
        IValidator<ProductRequest> validator,
        IValidator<ProductListQuery> queryValidator,
        IValidator<StockAdjustmentRequest> stockValidator,
        TimeProvider clock,
        ILogger<ProductService> logger)
    {
        _products = products;
        _categories = categories;
        _categoryService = categoryService;
        _settingService = settingService;
        _cache = cache;
        _mediator = mediator;
        _validator = validator;
        _queryValidator = queryValidator;
        _stockValidator = stockValidator;
        _clock = clock;
        _logger = logger;
    }

    public async Task<PagedResult<ProductSummaryDto>> SearchAsync(ProductListQuery query, bool includeUnpublished, CancellationToken cancellationToken = default)
    {
        await _queryValidator.ValidateAndThrowAsync(query, cancellationToken);

        var catalog = await _settingService.LoadAsync<CatalogSettings>(cancellationToken);
        var pageSize = Math.Min(query.PageSize ?? catalog.DefaultPageSize, catalog.MaxPageSize);
        var showUnpublished = includeUnpublished && query.IncludeUnpublished;

        var criteria = new ProductSearchCriteria
        {
            SearchTerm = query.Search?.Trim(),
            CategoryId = string.IsNullOrWhiteSpace(query.CategoryId) ? null : query.CategoryId,
            MinPrice = query.MinPrice,
            MaxPrice = query.MaxPrice,
            InStockOnly = query.InStock || (!showUnpublished && !catalog.ShowOutOfStockProducts),
            PublishedOnly = !showUnpublished,
            SortBy = ParseSortField(query.SortBy),
            Descending = string.Equals(query.SortDirection, "desc", StringComparison.OrdinalIgnoreCase)
                || (string.IsNullOrEmpty(query.SortDirection) && ParseSortField(query.SortBy) == ProductSortField.Newest),
            Page = query.Page,
            PageSize = pageSize
        };

        var page = await _products.SearchAsync(criteria, cancellationToken);
        var categoryNames = await GetCategoryNamesAsync(cancellationToken);

        return page.Map(p => p.ToSummaryDto(categoryNames.GetValueOrDefault(p.CategoryId)));
    }

    public async Task<ProductDto> GetByIdAsync(string id, bool includeUnpublished, CancellationToken cancellationToken = default)
    {
        var catalog = await _settingService.LoadAsync<CatalogSettings>(cancellationToken);

        // Not-found throws inside the factory so misses are never cached.
        var product = await _cache.GetAsync(
            CacheKeys.ForProduct(id),
            async () => await _products.GetByIdAsync(id, cancellationToken) ?? throw new NotFoundException(nameof(Product), id),
            catalog.ProductCacheMinutes);

        if (!product.Published && !includeUnpublished)
            throw new NotFoundException(nameof(Product), id);

        var categoryNames = await GetCategoryNamesAsync(cancellationToken);
        return product.ToDto(categoryNames.GetValueOrDefault(product.CategoryId));
    }

    public async Task<ProductDto> CreateAsync(ProductRequest request, CancellationToken cancellationToken = default)
    {
        await _validator.ValidateAndThrowAsync(request, cancellationToken);

        var slug = ResolveSlug(request);
        await EnsureUniqueAsync(request, slug, excludeId: null, cancellationToken);
        await EnsureCategoryExistsAsync(request.CategoryId, cancellationToken);

        var product = new Product { CreatedOnUtc = _clock.GetUtcNow().UtcDateTime, StockQuantity = request.StockQuantity };
        product.Apply(request, slug);

        await _products.InsertAsync(product, cancellationToken);
        await _mediator.Publish(new EntityInserted<Product>(product), cancellationToken);

        var categoryNames = await GetCategoryNamesAsync(cancellationToken);
        return product.ToDto(categoryNames.GetValueOrDefault(product.CategoryId));
    }

    public async Task<ProductDto> UpdateAsync(string id, ProductRequest request, CancellationToken cancellationToken = default)
    {
        await _validator.ValidateAndThrowAsync(request, cancellationToken);

        var product = await _products.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException(nameof(Product), id);

        var slug = ResolveSlug(request);
        await EnsureUniqueAsync(request, slug, excludeId: id, cancellationToken);
        await EnsureCategoryExistsAsync(request.CategoryId, cancellationToken);

        // The stock level in the request is ignored here: a full replace would overwrite units that
        // orders reserved since the product was loaded. Use AdjustStockAsync to change stock.
        product.Apply(request, slug);
        product.UpdatedOnUtc = _clock.GetUtcNow().UtcDateTime;

        if (!await _products.UpdateDetailsAsync(product, cancellationToken))
            throw new NotFoundException(nameof(Product), id);

        product = await _products.GetByIdAsync(id, cancellationToken) ?? throw new NotFoundException(nameof(Product), id);
        await _mediator.Publish(new EntityUpdated<Product>(product), cancellationToken);

        var categoryNames = await GetCategoryNamesAsync(cancellationToken);
        return product.ToDto(categoryNames.GetValueOrDefault(product.CategoryId));
    }

    public async Task<ProductDto> AdjustStockAsync(string id, StockAdjustmentRequest request, CancellationToken cancellationToken = default)
    {
        await _stockValidator.ValidateAndThrowAsync(request, cancellationToken);

        var current = await _products.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException(nameof(Product), id);

        var product = await _products.AdjustStockAsync(id, request.Delta, cancellationToken);
        if (product is null)
        {
            var latest = await _products.GetByIdAsync(id, cancellationToken) ?? throw new NotFoundException(nameof(Product), id);
            throw new InsufficientStockException(id, current.Name, -request.Delta, latest.StockQuantity);
        }

        _logger.LogInformation("Stock of {ProductId} adjusted by {Delta} to {StockQuantity}. Reason: {Reason}",
            id, request.Delta, product.StockQuantity, request.Reason ?? "(none)");

        await _mediator.Publish(new EntityUpdated<Product>(product), cancellationToken);

        var categoryNames = await GetCategoryNamesAsync(cancellationToken);
        return product.ToDto(categoryNames.GetValueOrDefault(product.CategoryId));
    }

    public async Task DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        var product = await _products.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException(nameof(Product), id);

        await _products.DeleteAsync(product, cancellationToken);
        await _mediator.Publish(new EntityDeleted<Product>(product), cancellationToken);
    }

    private static ProductSortField ParseSortField(string? sortBy) =>
        sortBy?.ToLowerInvariant() switch
        {
            "name" => ProductSortField.Name,
            "price" => ProductSortField.Price,
            "stock" => ProductSortField.Stock,
            _ => ProductSortField.Newest
        };

    private static string ResolveSlug(ProductRequest request) =>
        string.IsNullOrWhiteSpace(request.Slug) ? SlugGenerator.Generate(request.Name) : request.Slug.Trim();

    private async Task EnsureUniqueAsync(ProductRequest request, string slug, string? excludeId, CancellationToken cancellationToken)
    {
        var sku = request.Sku.Trim().ToUpperInvariant();
        if (await _products.AnyAsync(p => p.Sku == sku && p.Id != excludeId, cancellationToken))
            throw new ConflictException("sku_taken", $"Another product already uses the SKU '{sku}'.");

        if (await _products.AnyAsync(p => p.Slug == slug && p.Id != excludeId, cancellationToken))
            throw new ConflictException("slug_taken", $"Another product already uses the slug '{slug}'.");
    }

    private async Task EnsureCategoryExistsAsync(string categoryId, CancellationToken cancellationToken)
    {
        if (!await _categories.AnyAsync(c => c.Id == categoryId, cancellationToken))
            throw new DomainException("invalid_category", $"Category '{categoryId}' does not exist.");
    }

    private async Task<Dictionary<string, string>> GetCategoryNamesAsync(CancellationToken cancellationToken)
    {
        var categories = await _categoryService.GetAllAsync(includeUnpublished: true, cancellationToken);
        return categories.ToDictionary(c => c.Id, c => c.Name);
    }
}
