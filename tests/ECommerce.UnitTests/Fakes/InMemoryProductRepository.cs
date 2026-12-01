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

    public Task<bool> UpdateDetailsAsync(Product product, CancellationToken cancellationToken = default) =>
        Task.FromResult(Mutate(product.Id, stored =>
        {
            var stock = stored.StockQuantity;
            foreach (var property in typeof(Product).GetProperties().Where(p => p.CanWrite))
                property.SetValue(stored, property.GetValue(product));
            stored.StockQuantity = stock;
            return true;
        }) is not null);

    public Task<Product?> AdjustStockAsync(string productId, int delta, CancellationToken cancellationToken = default) =>
        Task.FromResult(Mutate(productId, stored =>
        {
            if (stored.StockQuantity + delta < 0)
                return false;
            stored.StockQuantity += delta;
            return true;
        }));
}
