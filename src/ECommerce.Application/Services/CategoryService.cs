using ECommerce.Application.DTOs.Catalog;
using ECommerce.Application.Interfaces.Caching;
using ECommerce.Application.Interfaces.Persistence;
using ECommerce.Application.Mappings;
using ECommerce.Domain.Entities;
using ECommerce.Domain.Events;
using ECommerce.Domain.Exceptions;
using ECommerce.SharedKernel.Mediator;
using FluentValidation;

namespace ECommerce.Application.Services;

public sealed class CategoryService : ICategoryService
{
    private readonly IRepository<Category> _categories;
    private readonly IRepository<Product> _products;
    private readonly ICacheBase _cache;
    private readonly IMediator _mediator;
    private readonly IValidator<CategoryRequest> _validator;
    private readonly TimeProvider _clock;

    public CategoryService(
        IRepository<Category> categories,
        IRepository<Product> products,
        ICacheBase cache,
        IMediator mediator,
        IValidator<CategoryRequest> validator,
        TimeProvider clock)
    {
        _categories = categories;
        _products = products;
        _cache = cache;
        _mediator = mediator;
        _validator = validator;
        _clock = clock;
    }

    public async Task<IReadOnlyList<CategoryDto>> GetAllAsync(bool includeUnpublished = false, CancellationToken cancellationToken = default)
    {
        var all = await _cache.GetAsync<IReadOnlyList<CategoryDto>>(CacheKeys.CategoriesAll, async () =>
        {
            var categories = await _categories.GetAllAsync(cancellationToken);
            return categories
                .OrderBy(c => c.DisplayOrder)
                .ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
                .Select(c => c.ToDto())
                .ToList();
        });

        return includeUnpublished ? all : all.Where(c => c.Published).ToList();
    }

    public async Task<CategoryDto> GetByIdAsync(string id, bool includeUnpublished = false, CancellationToken cancellationToken = default)
    {
        var all = await GetAllAsync(includeUnpublished, cancellationToken);
        return all.FirstOrDefault(c => c.Id == id) ?? throw new NotFoundException(nameof(Category), id);
    }

    public async Task<CategoryDto> CreateAsync(CategoryRequest request, CancellationToken cancellationToken = default)
    {
        await _validator.ValidateAndThrowAsync(request, cancellationToken);

        var slug = ResolveSlug(request);
        await EnsureSlugIsFreeAsync(slug, excludeId: null, cancellationToken);
        await EnsureParentIsValidAsync(request.ParentCategoryId, selfId: null, cancellationToken);

        var category = new Category { CreatedOnUtc = _clock.GetUtcNow().UtcDateTime };
        category.Apply(request, slug);

        await _categories.InsertAsync(category, cancellationToken);
        await _mediator.Publish(new EntityInserted<Category>(category), cancellationToken);

        return category.ToDto();
    }

    public async Task<CategoryDto> UpdateAsync(string id, CategoryRequest request, CancellationToken cancellationToken = default)
    {
        await _validator.ValidateAndThrowAsync(request, cancellationToken);

        var category = await _categories.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException(nameof(Category), id);

        var slug = ResolveSlug(request);
        await EnsureSlugIsFreeAsync(slug, excludeId: id, cancellationToken);
        await EnsureParentIsValidAsync(request.ParentCategoryId, selfId: id, cancellationToken);

        category.Apply(request, slug);
        category.UpdatedOnUtc = _clock.GetUtcNow().UtcDateTime;

        await _categories.UpdateAsync(category, cancellationToken);
        await _mediator.Publish(new EntityUpdated<Category>(category), cancellationToken);

        return category.ToDto();
    }

    public async Task DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        var category = await _categories.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException(nameof(Category), id);

        if (await _products.AnyAsync(p => p.CategoryId == id, cancellationToken))
            throw new ConflictException("category_in_use", "The category still has products. Move or delete them first.");

        if (await _categories.AnyAsync(c => c.ParentCategoryId == id, cancellationToken))
            throw new ConflictException("category_has_children", "The category has subcategories. Delete or move them first.");

        await _categories.DeleteAsync(category, cancellationToken);
        await _mediator.Publish(new EntityDeleted<Category>(category), cancellationToken);
    }

    private static string ResolveSlug(CategoryRequest request) =>
        string.IsNullOrWhiteSpace(request.Slug) ? SlugGenerator.Generate(request.Name) : request.Slug.Trim();

    private async Task EnsureSlugIsFreeAsync(string slug, string? excludeId, CancellationToken cancellationToken)
    {
        var taken = await _categories.AnyAsync(c => c.Slug == slug && c.Id != excludeId, cancellationToken);
        if (taken)
            throw new ConflictException("slug_taken", $"Another category already uses the slug '{slug}'.");
    }

    private async Task EnsureParentIsValidAsync(string? parentId, string? selfId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(parentId))
            return;

        if (parentId == selfId)
            throw new DomainException("invalid_parent", "A category cannot be its own parent.");

        if (!await _categories.AnyAsync(c => c.Id == parentId, cancellationToken))
            throw new DomainException("invalid_parent", $"Parent category '{parentId}' does not exist.");
    }
}
