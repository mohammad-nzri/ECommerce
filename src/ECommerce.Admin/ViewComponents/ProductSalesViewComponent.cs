using ECommerce.Application.Interfaces.Persistence;
using ECommerce.Domain.Entities;
using ECommerce.Domain.Enums;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.Admin.ViewComponents;

public sealed record ProductSalesModel(int UnitsSold, decimal Revenue, string Currency, IReadOnlyList<Order> RecentOrders, string ProductId);

public sealed class ProductSalesViewComponent : ViewComponent
{
    private readonly IRepository<Order> _orders;

    public ProductSalesViewComponent(IRepository<Order> orders)
    {
        _orders = orders;
    }

    public async Task<IViewComponentResult> InvokeAsync(string productId)
    {
        var orders = await _orders.FindAsync(o => o.Items.Any(i => i.ProductId == productId) && o.Status != OrderStatus.Cancelled);
        var lines = orders.SelectMany(o => o.Items.Where(i => i.ProductId == productId)).ToList();

        var model = new ProductSalesModel(
            lines.Sum(l => l.Quantity),
            lines.Sum(l => l.LineTotal),
            orders.FirstOrDefault()?.Currency ?? string.Empty,
            orders.OrderByDescending(o => o.CreatedOnUtc).Take(10).ToList(),
            productId);

        return View(model);
    }
}
