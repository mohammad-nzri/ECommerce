using ECommerce.Application.Interfaces.Persistence;
using ECommerce.Domain.Entities;

namespace ECommerce.Application.Services;

/// <summary>
/// Optimistic writes for carts, shared by the cart service and checkout.
/// </summary>
public static class CartWriter
{
    public const int MaxAttempts = 10;

    /// <summary>
    /// A short, growing, randomised pause before retrying, so writers that keep colliding spread out.
    /// </summary>
    public static Task BackOffAsync(int attempt, CancellationToken cancellationToken) =>
        Task.Delay(TimeSpan.FromMilliseconds(Random.Shared.Next(5, 20) * attempt), cancellationToken);

    /// <summary>
    /// Inserts a new cart or replaces the stored one if it still has the version that was read. Returns
    /// false when another writer got there first (including a parallel first insert for the same user).
    /// </summary>
    public static async Task<bool> TrySaveAsync(Cart cart, IRepository<Cart> carts, TimeProvider clock, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var expected = cart.Version;
        cart.Version = (expected ?? 0) + 1;

        if (string.IsNullOrEmpty(cart.Id))
        {
            cart.CreatedOnUtc = now;
            try
            {
                await carts.InsertAsync(cart, cancellationToken);
                return true;
            }
            catch (DuplicateKeyException)
            {
                cart.Id = string.Empty;
                return false;
            }
        }

        cart.UpdatedOnUtc = now;
        var id = cart.Id;
        return await carts.UpdateAsync(cart, c => c.Id == id && c.Version == expected, cancellationToken);
    }
}
