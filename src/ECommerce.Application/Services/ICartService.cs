using ECommerce.Application.DTOs.Cart;

namespace ECommerce.Application.Services;

/// <summary>
/// Cart operations for the current user.
/// </summary>
public interface ICartService
{
    Task<CartDto> GetAsync(CancellationToken cancellationToken = default);

    Task<CartDto> AddItemAsync(AddCartItemRequest request, CancellationToken cancellationToken = default);

    Task<CartDto> UpdateItemAsync(string productId, UpdateCartItemRequest request, CancellationToken cancellationToken = default);

    Task<CartDto> RemoveItemAsync(string productId, CancellationToken cancellationToken = default);

    Task ClearAsync(CancellationToken cancellationToken = default);
}
