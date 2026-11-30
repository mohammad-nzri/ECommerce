using ECommerce.Domain.Entities;
using ECommerce.SharedKernel.Paging;

namespace ECommerce.Application.Interfaces.Persistence;

public interface IProductRepository : IRepository<Product>
{
    Task<PagedResult<Product>> SearchAsync(ProductSearchCriteria criteria, CancellationToken cancellationToken = default);
}
