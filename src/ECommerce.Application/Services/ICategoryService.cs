using ECommerce.Application.DTOs.Catalog;

namespace ECommerce.Application.Services;

public interface ICategoryService
{
    Task<IReadOnlyList<CategoryDto>> GetAllAsync(bool includeUnpublished = false, CancellationToken cancellationToken = default);

    Task<CategoryDto> GetByIdAsync(string id, bool includeUnpublished = false, CancellationToken cancellationToken = default);

    Task<CategoryDto> CreateAsync(CategoryRequest request, CancellationToken cancellationToken = default);

    Task<CategoryDto> UpdateAsync(string id, CategoryRequest request, CancellationToken cancellationToken = default);

    Task DeleteAsync(string id, CancellationToken cancellationToken = default);
}
