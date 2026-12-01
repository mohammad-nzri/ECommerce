using ECommerce.Application.DTOs.Cart;
using ECommerce.Application.Interfaces.Configuration;
using ECommerce.Application.Interfaces.Persistence;
using ECommerce.Application.Interfaces.Security;
using ECommerce.Domain.Entities;
using ECommerce.Domain.Exceptions;
using ECommerce.Domain.Settings;
using FluentValidation;

namespace ECommerce.Application.Services;

public sealed class CartService : ICartService
{
    private readonly IRepository<Cart> _carts;
    private readonly IProductRepository _products;
    private readonly ISettingService _settingService;
    private readonly ICurrentUser _currentUser;
    private readonly IValidator<AddCartItemRequest> _addValidator;
    private readonly IValidator<UpdateCartItemRequest> _updateValidator;
    private readonly TimeProvider _clock;

    public CartService(
        IRepository<Cart> carts,
        IProductRepository products,
        ISettingService settingService,
        ICurrentUser currentUser,
        IValidator<AddCartItemRequest> addValidator,
        IValidator<UpdateCartItemRequest> updateValidator,
        TimeProvider clock)
    {
        _carts = carts;
        _products = products;
        _settingService = settingService;
        _currentUser = currentUser;
        _addValidator = addValidator;
        _updateValidator = updateValidator;
        _clock = clock;
    }

    public async Task<CartDto> GetAsync(CancellationToken cancellationToken = default)
    {
        var cart = await LoadCartAsync(cancellationToken);
        return await BuildCartAsync(cart, cancellationToken);
    }

    public async Task<CartDto> AddItemAsync(AddCartItemRequest request, CancellationToken cancellationToken = default)
    {
        await _addValidator.ValidateAndThrowAsync(request, cancellationToken);

        var product = await GetPurchasableProductAsync(request.ProductId, cancellationToken);
        var cart = await ChangeCartAsync(async cart =>
        {
            var item = cart.FindItem(product.Id);
            // long arithmetic so a corrupted stored line can never wrap around.
            var newQuantity = (long)(item?.Quantity ?? 0) + request.Quantity;

            await EnsureQuantityAllowedAsync(product, newQuantity, cancellationToken);

            if (item is null)
                cart.Items.Add(new CartItem { ProductId = product.Id, Quantity = (int)newQuantity, AddedOnUtc = _clock.GetUtcNow().UtcDateTime });
            else
                item.Quantity = (int)newQuantity;
            return true;
        }, cancellationToken);

        return await BuildCartAsync(cart, cancellationToken);
    }

    public async Task<CartDto> UpdateItemAsync(string productId, UpdateCartItemRequest request, CancellationToken cancellationToken = default)
    {
        await _updateValidator.ValidateAndThrowAsync(request, cancellationToken);

        Product? product = null;
        var cart = await ChangeCartAsync(async cart =>
        {
            var item = cart.FindItem(productId) ?? throw new NotFoundException("Cart item", productId);
            product ??= await GetPurchasableProductAsync(productId, cancellationToken);

            await EnsureQuantityAllowedAsync(product, request.Quantity, cancellationToken);
            item.Quantity = request.Quantity;
            return true;
        }, cancellationToken);

        return await BuildCartAsync(cart, cancellationToken);
    }

    public async Task<CartDto> RemoveItemAsync(string productId, CancellationToken cancellationToken = default)
    {
        var cart = await ChangeCartAsync(cart =>
        {
            var item = cart.FindItem(productId) ?? throw new NotFoundException("Cart item", productId);
            cart.Items.Remove(item);
            return Task.FromResult(true);
        }, cancellationToken);

        return await BuildCartAsync(cart, cancellationToken);
    }

    public async Task ClearAsync(CancellationToken cancellationToken = default)
    {
        await ChangeCartAsync(cart =>
        {
            if (cart.Items.Count == 0)
                return Task.FromResult(false);

            cart.Items.Clear();
            return Task.FromResult(true);
        }, cancellationToken);
    }

    private async Task<Cart> LoadCartAsync(CancellationToken cancellationToken)
    {
        var userId = _currentUser.RequireUserId();
        return await _carts.FirstOrDefaultAsync(c => c.UserId == userId, cancellationToken)
            ?? new Cart { UserId = userId };
    }

    /// <summary>
    /// Reads the cart, applies <paramref name="change"/> and saves it only if nobody else wrote it in the
    /// meantime; otherwise starts again from the fresh copy. The change returns false when there is
    /// nothing to save.
    /// </summary>
    private async Task<Cart> ChangeCartAsync(Func<Cart, Task<bool>> change, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            var cart = await LoadCartAsync(cancellationToken);
            if (!await change(cart) || await CartWriter.TrySaveAsync(cart, _carts, _clock, cancellationToken))
                return cart;

            if (attempt == CartWriter.MaxAttempts)
                throw new ConflictException("cart_conflict", "Your cart was changed by another request. Please try again.");

            await CartWriter.BackOffAsync(attempt, cancellationToken);
        }
    }

    private async Task<Product> GetPurchasableProductAsync(string productId, CancellationToken cancellationToken)
    {
        var product = await _products.GetByIdAsync(productId, cancellationToken);
        if (product is null || !product.Published)
            throw new NotFoundException(nameof(Product), productId);

        return product;
    }

    private async Task EnsureQuantityAllowedAsync(Product product, long quantity, CancellationToken cancellationToken)
    {
        var orderSettings = await _settingService.LoadAsync<OrderSettings>(cancellationToken);

        if (quantity < 1)
            throw new DomainException("invalid_quantity", "Quantity must be at least 1.");

        if (quantity > Math.Min(orderSettings.MaxQuantityPerItem, CartItem.MaxQuantity))
            throw new DomainException("quantity_limit_exceeded",
                $"You can order at most {orderSettings.MaxQuantityPerItem} unit(s) of a single product.");

        if (quantity > product.StockQuantity)
            throw new InsufficientStockException(product.Id, product.Name, (int)quantity, product.StockQuantity);
    }

    private async Task<CartDto> BuildCartAsync(Cart cart, CancellationToken cancellationToken)
    {
        var orderSettings = await _settingService.LoadAsync<OrderSettings>(cancellationToken);
        var storeSettings = await _settingService.LoadAsync<StoreSettings>(cancellationToken);

        if (cart.Items.Count == 0)
            return new CartDto { Currency = storeSettings.Currency };

        var ids = cart.Items.Select(i => i.ProductId).ToList();
        var products = (await _products.FindAsync(p => ids.Contains(p.Id), cancellationToken)).ToDictionary(p => p.Id);

        var warnings = new List<string>();
        var lines = new List<CartLineDto>(cart.Items.Count);

        foreach (var item in cart.Items.OrderBy(i => i.AddedOnUtc))
        {
            products.TryGetValue(item.ProductId, out var product);
            var available = product is { Published: true } && product.StockQuantity >= item.Quantity;

            if (product is null || !product.Published)
                warnings.Add($"Product '{item.ProductId}' is no longer available.");
            else if (!available)
                warnings.Add($"Only {product.StockQuantity} unit(s) of '{product.Name}' are left.");

            var unitPrice = product?.Price ?? 0;
            lines.Add(new CartLineDto
            {
                ProductId = item.ProductId,
                ProductName = product?.Name ?? "Unavailable product",
                Sku = product?.Sku ?? string.Empty,
                PictureUrl = product?.Pictures.OrderBy(p => p.DisplayOrder).FirstOrDefault()?.Url,
                UnitPrice = unitPrice,
                Quantity = item.Quantity,
                LineTotal = unitPrice * item.Quantity,
                AvailableQuantity = product?.StockQuantity ?? 0,
                IsAvailable = available
            });
        }

        var subtotal = lines.Where(l => l.IsAvailable).Sum(l => l.LineTotal);
        var shipping = ShippingCalculator.Calculate(subtotal, orderSettings);

        if (orderSettings.MinimumOrderTotal > 0 && subtotal < orderSettings.MinimumOrderTotal)
            warnings.Add($"The minimum order total is {orderSettings.MinimumOrderTotal:0.00} {storeSettings.Currency}.");

        return new CartDto
        {
            Items = lines,
            TotalQuantity = cart.TotalQuantity,
            Subtotal = subtotal,
            ShippingFee = shipping,
            Total = subtotal + shipping,
            Currency = storeSettings.Currency,
            Warnings = warnings
        };
    }
}
