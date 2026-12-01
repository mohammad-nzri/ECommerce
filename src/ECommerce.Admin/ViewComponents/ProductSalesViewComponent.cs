using ECommerce.Application.Interfaces.Persistence;
using ECommerce.Domain.Entities;
using ECommerce.Domain.Enums;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.Admin.ViewComponents;

public sealed record ProductSalesModel(int UnitsSold, decimal Revenue, string Currency, IReadOnlyList<Order> RecentOrders, string ProductId);

public sealed class ProductSalesViewComponent : ViewComponent
{
    private readonly IRepository<Order> _orders;
    private readonly IOrderStatistics _statistics;

    public ProductSalesViewComponent(IRepository<Order> orders, IOrderStatistics statistics)
    {
        _orders = orders;
        _statistics = statistics;
    }

    public async Task<IViewComponentResult> InvokeAsync(string productId)
    {
        var sales = await _statistics.ProductSalesAsync(productId);
        var recent = await _orders.GetPagedAsync(
            o => o.Items.Any(i => i.ProductId == productId) && o.Status != OrderStatus.Cancelled,
            o => o.CreatedOnUtc, descending: true, 1, 10);

        var model = new ProductSalesModel(
            (int)sales.UnitsSold,
            sales.Revenue,
            recent.Items.FirstOrDefault()?.Currency ?? string.Empty,
            recent.Items,
            productId);

        return View(model);
    }
}
