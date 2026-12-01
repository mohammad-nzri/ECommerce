using System.Linq.Expressions;
using ECommerce.Domain.Entities;

namespace ECommerce.UnitTests.Fakes;

/// <summary>
/// A cart repository that lets a test change the stored cart at an exact moment, the way a parallel
/// request would: right after the next read, or right before the next update.
/// </summary>
public sealed class RacingCartRepository : InMemoryRepository<Cart>
{
    private Action<Cart>? _afterNextRead;
    private Action<Cart>? _beforeNextUpdate;

    public void AfterNextRead(Action<Cart> change) => _afterNextRead = change;

    public void BeforeNextUpdate(Action<Cart> change) => _beforeNextUpdate = change;

    public override async Task<Cart?> FirstOrDefaultAsync(Expression<Func<Cart, bool>> filter, CancellationToken cancellationToken = default)
    {
        var cart = await base.FirstOrDefaultAsync(filter, cancellationToken);
        if (cart is not null && Interlocked.Exchange(ref _afterNextRead, null) is { } change)
            Concurrently(cart.Id, change);
        return cart;
    }

    public override Task<bool> UpdateAsync(Cart entity, Expression<Func<Cart, bool>> expectedState, CancellationToken cancellationToken = default)
    {
        if (Interlocked.Exchange(ref _beforeNextUpdate, null) is { } change)
            Concurrently(entity.Id, change);
        return base.UpdateAsync(entity, expectedState, cancellationToken);
    }

    private void Concurrently(string id, Action<Cart> change) => Mutate(id, cart =>
    {
        change(cart);
        cart.Version = (cart.Version ?? 0) + 1;
        return true;
    });
}
