using ECommerce.Application.Interfaces.Caching;
using ECommerce.Domain.Entities;
using ECommerce.Domain.Enums;
using ECommerce.Domain.Events;
using ECommerce.SharedKernel.Mediator;

namespace ECommerce.Application.EventHandlers;

/// <summary>
/// Drops cached catalog data whenever the underlying documents change. Stock changes caused by
/// orders count as product changes because cached product details include the stock level.
/// </summary>
public sealed class CatalogCacheInvalidationHandler :
    INotificationHandler<EntityInserted<Product>>,
    INotificationHandler<EntityUpdated<Product>>,
    INotificationHandler<EntityDeleted<Product>>,
    INotificationHandler<EntityInserted<Category>>,
    INotificationHandler<EntityUpdated<Category>>,
    INotificationHandler<EntityDeleted<Category>>,
    INotificationHandler<OrderPlacedEvent>,
    INotificationHandler<OrderStatusChangedEvent>,
    INotificationHandler<ProductStockReleasedEvent>
{
    private readonly ICacheBase _cache;

    public CatalogCacheInvalidationHandler(ICacheBase cache)
    {
        _cache = cache;
    }

    public Task Handle(EntityInserted<Product> notification, CancellationToken cancellationToken) =>
        _cache.RemoveByPrefixAsync(CacheKeys.ProductPrefix);

    public Task Handle(EntityUpdated<Product> notification, CancellationToken cancellationToken) =>
        _cache.RemoveAsync(CacheKeys.ForProduct(notification.Entity.Id));

    public Task Handle(EntityDeleted<Product> notification, CancellationToken cancellationToken) =>
        _cache.RemoveAsync(CacheKeys.ForProduct(notification.Entity.Id));

    public Task Handle(EntityInserted<Category> notification, CancellationToken cancellationToken) =>
        _cache.RemoveByPrefixAsync(CacheKeys.CategoryPrefix);

    // Product details carry the category name, so a rename has to reach them too.
    public async Task Handle(EntityUpdated<Category> notification, CancellationToken cancellationToken)
    {
        await _cache.RemoveByPrefixAsync(CacheKeys.CategoryPrefix);
        await _cache.RemoveByPrefixAsync(CacheKeys.ProductPrefix);
    }

    public Task Handle(EntityDeleted<Category> notification, CancellationToken cancellationToken) =>
        _cache.RemoveByPrefixAsync(CacheKeys.CategoryPrefix);

    public Task Handle(OrderPlacedEvent notification, CancellationToken cancellationToken) =>
        RemoveProductsAsync(notification.Order);

    public Task Handle(OrderStatusChangedEvent notification, CancellationToken cancellationToken) =>
        notification.Order.Status == OrderStatus.Cancelled ? RemoveProductsAsync(notification.Order) : Task.CompletedTask;

    public Task Handle(ProductStockReleasedEvent notification, CancellationToken cancellationToken) =>
        RemoveProductsAsync(notification.ProductIds);

    private Task RemoveProductsAsync(Order order) =>
        RemoveProductsAsync(order.Items.Select(i => i.ProductId).Distinct());

    private async Task RemoveProductsAsync(IEnumerable<string> productIds)
    {
        foreach (var productId in productIds)
            await _cache.RemoveAsync(CacheKeys.ForProduct(productId));
    }
}
