using ECommerce.Application.DTOs.Catalog;
using ECommerce.SharedKernel.Paging;

namespace ECommerce.Application.Services;

public interface IProductService
{
    Task<PagedResult<ProductSummaryDto>> SearchAsync(ProductListQuery query, bool includeUnpublished, CancellationToken cancellationToken = default);

    Task<ProductDto> GetByIdAsync(string id, bool includeUnpublished, CancellationToken cancellationToken = default);

    Task<ProductDto> CreateAsync(ProductRequest request, CancellationToken cancellationToken = default);

    Task<ProductDto> UpdateAsync(string id, ProductRequest request, CancellationToken cancellationToken = default);

    Task DeleteAsync(string id, CancellationToken cancellationToken = default);
}
