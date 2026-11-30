using ECommerce.Application.DTOs.Catalog;
using ECommerce.Application.DTOs.Orders;
using ECommerce.Domain.Enums;

namespace ECommerce.Application.Services;

public sealed record DashboardSummary
{
    public long ProductCount { get; init; }

    public long CategoryCount { get; init; }

    public long CustomerCount { get; init; }

    public IReadOnlyDictionary<OrderStatus, long> OrdersByStatus { get; init; } = new Dictionary<OrderStatus, long>();

    public decimal RevenueLast30Days { get; init; }

    public string Currency { get; init; } = "USD";

    public IReadOnlyList<ProductSummaryDto> LowStockProducts { get; init; } = [];

    public IReadOnlyList<OrderSummaryDto> RecentOrders { get; init; } = [];
}

public interface IDashboardService
{
    Task<DashboardSummary> GetSummaryAsync(CancellationToken cancellationToken = default);
}
