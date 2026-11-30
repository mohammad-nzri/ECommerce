using ECommerce.Application.Interfaces.Caching;
using ECommerce.Domain.Events;
using ECommerce.Domain.Security;
using ECommerce.SharedKernel.Mediator;

namespace ECommerce.Application.EventHandlers;

public sealed class PermissionCacheInvalidationHandler :
    INotificationHandler<EntityInserted<PermissionRecord>>,
    INotificationHandler<EntityUpdated<PermissionRecord>>
{
    private readonly ICacheBase _cache;

    public PermissionCacheInvalidationHandler(ICacheBase cache)
    {
        _cache = cache;
    }

    public Task Handle(EntityInserted<PermissionRecord> notification, CancellationToken cancellationToken) =>
        _cache.RemoveByPrefixAsync(CacheKeys.PermissionPrefix);

    public Task Handle(EntityUpdated<PermissionRecord> notification, CancellationToken cancellationToken) =>
        _cache.RemoveByPrefixAsync(CacheKeys.PermissionPrefix);
}
