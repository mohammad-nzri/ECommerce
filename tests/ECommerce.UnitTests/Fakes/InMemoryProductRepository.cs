using ECommerce.Application.Interfaces.Persistence;
using ECommerce.Domain.Entities;
using ECommerce.SharedKernel.Paging;

namespace ECommerce.UnitTests.Fakes;

public sealed class InMemoryProductRepository : InMemoryRepository<Product>, IProductRepository
{
    public Task<PagedResult<Product>> SearchAsync(ProductSearchCriteria criteria, CancellationToken cancellationToken = default)
    {
        var query = Documents.AsEnumerable();
        if (criteria.PublishedOnly)
            query = query.Where(p => p.Published);
        if (!string.IsNullOrEmpty(criteria.SearchTerm))
            query = query.Where(p => p.Name.Contains(criteria.SearchTerm, StringComparison.OrdinalIgnoreCase));

        var list = query.ToList();
        var items = list.Skip((criteria.Page - 1) * criteria.PageSize).Take(criteria.PageSize).ToList();
        return Task.FromResult(new PagedResult<Product>(items, criteria.Page, criteria.PageSize, list.Count));
    }
}
