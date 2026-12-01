using ECommerce.Domain.Entities;
using ECommerce.SharedKernel.Paging;

namespace ECommerce.Application.Interfaces.Persistence;

public interface IProductRepository : IRepository<Product>
{
    Task<PagedResult<Product>> SearchAsync(ProductSearchCriteria criteria, CancellationToken cancellationToken = default);

    /// <summary>
    /// Writes the editable catalog fields of <paramref name="product"/> without touching
    /// <see cref="Product.StockQuantity"/>, which only changes through reservations, releases and
    /// <see cref="AdjustStockAsync"/>. Returns false when the product no longer exists.
    /// </summary>
    Task<bool> UpdateDetailsAsync(Product product, CancellationToken cancellationToken = default);

    /// <summary>
    /// Atomically adds <paramref name="delta"/> to the stock level. Returns the updated product, or
    /// null when the product does not exist or the change would take the stock below zero.
    /// </summary>
    Task<Product?> AdjustStockAsync(string productId, int delta, CancellationToken cancellationToken = default);
}
