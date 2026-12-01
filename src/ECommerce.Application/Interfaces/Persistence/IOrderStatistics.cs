using ECommerce.Domain.Enums;

namespace ECommerce.Application.Interfaces.Persistence;

/// <summary>
/// Order figures computed by the database, so reports never load whole order sets into memory.
/// </summary>
public interface IOrderStatistics
{
    /// <summary>Sum of order totals placed since <paramref name="sinceUtc"/> with one of <paramref name="statuses"/>.</summary>
    Task<decimal> RevenueAsync(DateTime sinceUtc, IReadOnlyCollection<OrderStatus> statuses, CancellationToken cancellationToken = default);

    /// <summary>Units sold and revenue of one product over all orders that were not cancelled.</summary>
    Task<ProductSales> ProductSalesAsync(string productId, CancellationToken cancellationToken = default);
}

public sealed record ProductSales(long UnitsSold, decimal Revenue);
