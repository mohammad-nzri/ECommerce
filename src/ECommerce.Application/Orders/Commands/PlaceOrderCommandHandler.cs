using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ECommerce.Application.DTOs.Orders;
using ECommerce.Application.Interfaces.Configuration;
using ECommerce.Application.Interfaces.Persistence;
using ECommerce.Application.Mappings;
using ECommerce.Application.Services;
using ECommerce.Domain.Entities;
using ECommerce.Domain.Enums;
using ECommerce.Domain.Events;
using ECommerce.Domain.Exceptions;
using ECommerce.Domain.Settings;
using ECommerce.SharedKernel.Mediator;
using FluentValidation;
using Microsoft.Extensions.Logging;

namespace ECommerce.Application.Orders.Commands;

/// <summary>
/// Turns the customer's cart into an order.
/// </summary>
/// <remarks>
/// Stock is reserved with one guarded increment per line (<c>stock &gt;= qty</c>), so two customers can
/// never buy the last unit twice. The decrements, the order insert and the cart reset run in one
/// transaction; on a standalone server without transactions the decrements are rolled back by hand.
/// <para>
/// Requests that share an Idempotency-Key can arrive at the same time. Only one can insert the order
/// (unique index on user + key); every other one ends up returning that order as a replay, whether it
/// loses on the index, finds the cart already emptied or the stock already taken by the winner.
/// </para>
/// </remarks>
public sealed class PlaceOrderCommandHandler : IRequestHandler<PlaceOrderCommand, PlaceOrderResult>
{
    /// <summary>Name of the unique index on (userId, idempotencyKey); see the index migration.</summary>
    public const string IdempotencyIndex = "ux_orders_user_idempotency_key";

    private const int MaxOrderNumberAttempts = 3;

    public const int MaxIdempotencyKeyLength = 64;

    private readonly IRepository<Order> _orders;
    private readonly IRepository<Cart> _carts;
    private readonly IProductRepository _products;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ISettingService _settingService;
    private readonly IMediator _mediator;
    private readonly IValidator<PlaceOrderRequest> _validator;
    private readonly TimeProvider _clock;
    private readonly ILogger<PlaceOrderCommandHandler> _logger;

    public PlaceOrderCommandHandler(
        IRepository<Order> orders,
        IRepository<Cart> carts,
        IProductRepository products,
        IUnitOfWork unitOfWork,
        ISettingService settingService,
        IMediator mediator,
        IValidator<PlaceOrderRequest> validator,
        TimeProvider clock,
        ILogger<PlaceOrderCommandHandler> logger)
    {
        _orders = orders;
        _carts = carts;
        _products = products;
        _unitOfWork = unitOfWork;
        _settingService = settingService;
        _mediator = mediator;
        _validator = validator;
        _clock = clock;
        _logger = logger;
    }

    public async Task<PlaceOrderResult> Handle(PlaceOrderCommand command, CancellationToken cancellationToken)
    {
        ValidateIdempotencyKey(command.IdempotencyKey);
        await _validator.ValidateAndThrowAsync(command.Request, cancellationToken);

        var fingerprint = Fingerprint(command.Request);

        var replay = await FindReplayAsync(command, fingerprint, cancellationToken);
        if (replay is not null)
            return replay;

        var cart = await _carts.FirstOrDefaultAsync(c => c.UserId == command.UserId, cancellationToken);
        if (cart is null || cart.Items.Count == 0)
        {
            // A parallel request with the same key may have just placed the order and emptied the cart.
            return await FindReplayAsync(command, fingerprint, cancellationToken)
                ?? throw new DomainException("cart_empty", "Your cart is empty.");
        }

        var orderSettings = await _settingService.LoadAsync<OrderSettings>(cancellationToken);
        var storeSettings = await _settingService.LoadAsync<StoreSettings>(cancellationToken);
        var now = _clock.GetUtcNow().UtcDateTime;

        var order = new Order
        {
            OrderNumber = OrderNumberGenerator.Create(orderSettings.OrderNumberPrefix, now),
            UserId = command.UserId,
            CustomerEmail = command.CustomerEmail,
            Items = await SnapshotItemsAsync(cart, orderSettings, cancellationToken),
            Currency = storeSettings.Currency,
            ShippingAddress = command.Request.ShippingAddress.ToEntity(),
            CustomerNote = command.Request.Note?.Trim(),
            IdempotencyKey = command.IdempotencyKey,
            RequestFingerprint = fingerprint,
            Status = OrderStatus.Pending,
            CreatedOnUtc = now,
            StatusHistory = [new OrderStatusChange { To = OrderStatus.Pending, ChangedOnUtc = now, ChangedBy = command.CustomerEmail }]
        };

        order.Subtotal = order.Items.Sum(i => i.LineTotal);
        order.ShippingFee = ShippingCalculator.Calculate(order.Subtotal, orderSettings);
        order.RecalculateTotals();

        if (order.Items.Count == 0 || order.Total <= 0)
            throw new DomainException("invalid_order_total", "An order must have a total greater than zero.");

        if (orderSettings.MinimumOrderTotal > 0 && order.Subtotal < orderSettings.MinimumOrderTotal)
            throw new DomainException("minimum_order_total",
                $"The minimum order total is {orderSettings.MinimumOrderTotal:0.00} {order.Currency}.");

        var reserved = new List<OrderItem>();
        var orderSaved = false;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await _unitOfWork.ExecuteAsync(async ct =>
                {
                    // The transaction body can be retried on transient errors, so start from a clean slate each time.
                    reserved.Clear();
                    orderSaved = false;

                    foreach (var item in order.Items)
                    {
                        var quantity = item.Quantity;
                        var productId = item.ProductId;

                        var reservedStock = await _products.IncrementAsync(
                            p => p.Id == productId && p.StockQuantity >= quantity,
                            p => p.StockQuantity,
                            -quantity,
                            ct);

                        if (!reservedStock)
                        {
                            var current = await _products.GetByIdAsync(productId, ct);
                            throw new InsufficientStockException(productId, item.ProductName, quantity, current?.StockQuantity ?? 0);
                        }

                        reserved.Add(item);
                    }

                    await _orders.InsertAsync(order, ct);
                    orderSaved = true;

                    await RemoveOrderedItemsAsync(command.UserId, order.Items, ct);

                    return order;
                }, cancellationToken);
                break;
            }
            catch (DuplicateKeyException ex) when (ex.IndexName is { } index && index != IdempotencyIndex && attempt < MaxOrderNumberAttempts)
            {
                // Another order drew the same number. Undo this attempt and try again with a new one.
                _logger.LogWarning("Order number {OrderNumber} was taken ({Index}); retrying with a new number", order.OrderNumber, index);
                await ReleaseIfNeededAsync(reserved, orderSaved);
                order.Id = string.Empty;
                order.OrderNumber = OrderNumberGenerator.Create(orderSettings.OrderNumberPrefix, now);
            }
            catch (DuplicateKeyException ex)
            {
                await ReleaseIfNeededAsync(reserved, orderSaved);
                if (ex.IndexName is { } index && index != IdempotencyIndex)
                    throw new ConflictException("order_number_conflict", "No free order number was found. Please try again.");

                // A concurrent request with the same idempotency key won the race.
                return await FindReplayAsync(command, fingerprint, cancellationToken) ?? throw new ConflictException(
                    "duplicate_order", "The order could not be created because of a conflicting request.");
            }
            catch (DomainException)
            {
                await ReleaseIfNeededAsync(reserved, orderSaved);

                // The winner of a same-key race may have taken the last units; answer with its order.
                var replayAfterFailure = await FindReplayAsync(command, fingerprint, cancellationToken);
                if (replayAfterFailure is not null)
                    return replayAfterFailure;

                throw;
            }
            catch
            {
                await ReleaseIfNeededAsync(reserved, orderSaved);
                throw;
            }
        }

        _logger.LogInformation("Order {OrderNumber} placed by {UserId} for {Total} {Currency}",
            order.OrderNumber, order.UserId, order.Total, order.Currency);

        await _mediator.Publish(new OrderPlacedEvent(order), cancellationToken);

        return new PlaceOrderResult(order.ToDto(), IsReplay: false);
    }

    private async Task<PlaceOrderResult?> FindReplayAsync(PlaceOrderCommand command, string fingerprint, CancellationToken cancellationToken)
    {
        var existing = await _orders.FirstOrDefaultAsync(
            o => o.UserId == command.UserId && o.IdempotencyKey == command.IdempotencyKey, cancellationToken);

        if (existing is null)
            return null;

        if (existing.RequestFingerprint != fingerprint)
            throw new ConflictException("idempotency_key_reused",
                "This Idempotency-Key was already used with a different request body.");

        return new PlaceOrderResult(existing.ToDto(), IsReplay: true);
    }

    private async Task<List<OrderItem>> SnapshotItemsAsync(Cart cart, OrderSettings settings, CancellationToken cancellationToken)
    {
        var ids = cart.Items.Select(i => i.ProductId).ToList();
        var products = (await _products.FindAsync(p => ids.Contains(p.Id), cancellationToken)).ToDictionary(p => p.Id);

        var items = new List<OrderItem>(cart.Items.Count);
        foreach (var cartItem in cart.Items)
        {
            if (!products.TryGetValue(cartItem.ProductId, out var product) || !product.Published)
                throw new DomainException("product_unavailable",
                    $"Product '{cartItem.ProductId}' is no longer available. Remove it from your cart to continue.");

            if (cartItem.Quantity < 1)
                throw new DomainException("invalid_quantity",
                    $"The quantity of '{product.Name}' in your cart is invalid. Update the cart to continue.");

            if (cartItem.Quantity > Math.Min(settings.MaxQuantityPerItem, CartItem.MaxQuantity))
                throw new DomainException("quantity_limit_exceeded",
                    $"You can order at most {settings.MaxQuantityPerItem} unit(s) of '{product.Name}'.");

            items.Add(new OrderItem
            {
                ProductId = product.Id,
                ProductName = product.Name,
                Sku = product.Sku,
                UnitPrice = product.Price,
                Quantity = cartItem.Quantity
            });
        }

        return items;
    }

    /// <summary>
    /// Takes the ordered quantities out of the cart, leaving anything that was added while the order
    /// was being placed. Without a transaction the order is the commit point: once it is stored,
    /// updating the cart is best effort and a failure there must not undo the order.
    /// </summary>
    private async Task RemoveOrderedItemsAsync(string userId, IReadOnlyCollection<OrderItem> ordered, CancellationToken cancellationToken)
    {
        if (_unitOfWork.SupportsTransactions)
        {
            await TryRemoveOrderedItemsAsync(userId, ordered, cancellationToken);
            return;
        }

        try
        {
            await TryRemoveOrderedItemsAsync(userId, ordered, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Order placed but the cart of user {UserId} could not be updated", userId);
        }
    }

    private async Task TryRemoveOrderedItemsAsync(string userId, IReadOnlyCollection<OrderItem> ordered, CancellationToken cancellationToken)
    {
        for (var attempt = 1; attempt <= CartWriter.MaxAttempts; attempt++)
        {
            var cart = await _carts.FirstOrDefaultAsync(c => c.UserId == userId, cancellationToken);
            if (cart is null)
                return;

            foreach (var line in ordered)
            {
                var item = cart.FindItem(line.ProductId);
                if (item is null)
                    continue;

                item.Quantity -= line.Quantity;
                if (item.Quantity <= 0)
                    cart.Items.Remove(item);
            }

            if (await CartWriter.TrySaveAsync(cart, _carts, _clock, cancellationToken))
                return;

            await CartWriter.BackOffAsync(attempt, cancellationToken);
        }

        throw new ConflictException("cart_conflict", "Your cart was changed while the order was placed. Please try again.");
    }

    private async Task ReleaseIfNeededAsync(List<OrderItem> reserved, bool orderSaved)
    {
        // With a transaction the database rolls the reservations back; once the order is stored the
        // reservations belong to it.
        if (_unitOfWork.SupportsTransactions || orderSaved || reserved.Count == 0)
            return;

        foreach (var item in reserved)
        {
            var productId = item.ProductId;
            await _products.IncrementAsync(p => p.Id == productId, p => p.StockQuantity, item.Quantity, CancellationToken.None);
        }

        _logger.LogWarning("Released stock for {Count} line(s) after a failed order attempt", reserved.Count);
        await _mediator.Publish(new ProductStockReleasedEvent(reserved.Select(i => i.ProductId).Distinct().ToList()), CancellationToken.None);
        reserved.Clear();
    }

    private static void ValidateIdempotencyKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Length > MaxIdempotencyKeyLength)
        {
            throw new ValidationException(
            [
                new FluentValidation.Results.ValidationFailure("Idempotency-Key",
                    $"The Idempotency-Key header is required and must be at most {MaxIdempotencyKeyLength} characters.")
            ]);
        }
    }

    private static string Fingerprint(PlaceOrderRequest request)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(request);
        return Convert.ToHexString(SHA256.HashData(json));
    }
}
