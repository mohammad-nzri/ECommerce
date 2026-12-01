using ECommerce.Application.Interfaces.Configuration;
using ECommerce.Application.Interfaces.Persistence;
using ECommerce.Application.Mappings;
using ECommerce.Domain.Entities;
using ECommerce.Domain.Enums;
using ECommerce.Domain.Settings;

namespace ECommerce.Application.Services;

public sealed class DashboardService : IDashboardService
{
    private static readonly OrderStatus[] RevenueStatuses = [OrderStatus.Paid, OrderStatus.Shipped, OrderStatus.Delivered];

    private readonly IProductRepository _products;
    private readonly IRepository<Category> _categories;
    private readonly IRepository<User> _users;
    private readonly IRepository<Order> _orders;
    private readonly IOrderStatistics _statistics;
    private readonly ISettingService _settingService;
    private readonly TimeProvider _clock;

    public DashboardService(
        IProductRepository products,
        IRepository<Category> categories,
        IRepository<User> users,
        IRepository<Order> orders,
        IOrderStatistics statistics,
        ISettingService settingService,
        TimeProvider clock)
    {
        _products = products;
        _categories = categories;
        _users = users;
        _orders = orders;
        _statistics = statistics;
        _settingService = settingService;
        _clock = clock;
    }

    public async Task<DashboardSummary> GetSummaryAsync(CancellationToken cancellationToken = default)
    {
        var since = _clock.GetUtcNow().UtcDateTime.AddDays(-30);
        var store = await _settingService.LoadAsync<StoreSettings>(cancellationToken);

        var byStatus = new Dictionary<OrderStatus, long>();
        foreach (var status in Enum.GetValues<OrderStatus>())
            byStatus[status] = await _orders.CountAsync(o => o.Status == status, cancellationToken);

        var revenue = await _statistics.RevenueAsync(since, RevenueStatuses, cancellationToken);
        var lowStock = await _products.GetPagedAsync(
            p => p.StockQuantity <= p.LowStockThreshold, p => p.StockQuantity, descending: false, 1, 10, cancellationToken);
        var recent = await _orders.GetPagedAsync(_ => true, o => o.CreatedOnUtc, descending: true, 1, 8, cancellationToken);

        return new DashboardSummary
        {
            ProductCount = await _products.CountAsync(cancellationToken: cancellationToken),
            CategoryCount = await _categories.CountAsync(cancellationToken: cancellationToken),
            CustomerCount = await _users.CountAsync(u => u.Role == UserRole.Customer, cancellationToken),
            OrdersByStatus = byStatus,
            RevenueLast30Days = revenue,
            Currency = store.Currency,
            LowStockProducts = lowStock.Items.Select(p => p.ToSummaryDto(null)).ToList(),
            RecentOrders = recent.Items.Select(o => o.ToSummaryDto()).ToList()
        };
    }
}
