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
/// </remarks>
public sealed class PlaceOrderCommandHandler : IRequestHandler<PlaceOrderCommand, PlaceOrderResult>
{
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
            throw new DomainException("cart_empty", "Your cart is empty.");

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

        if (orderSettings.MinimumOrderTotal > 0 && order.Subtotal < orderSettings.MinimumOrderTotal)
            throw new DomainException("minimum_order_total",
                $"The minimum order total is {orderSettings.MinimumOrderTotal:0.00} {order.Currency}.");

        var reserved = new List<OrderItem>();
        try
        {
            await _unitOfWork.ExecuteAsync(async ct =>
            {
                // The transaction body can be retried on transient errors, so start from a clean slate each time.
                reserved.Clear();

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

                cart.Items.Clear();
                cart.UpdatedOnUtc = now;
                await _carts.UpdateAsync(cart, ct);

                return order;
            }, cancellationToken);
        }
        catch (DuplicateKeyException)
        {
            // A concurrent request with the same idempotency key won the race.
            await ReleaseIfNeededAsync(reserved);
            return await FindReplayAsync(command, fingerprint, cancellationToken) ?? throw new ConflictException(
                "duplicate_order", "The order could not be created because of a conflicting request.");
        }
        catch
        {
            await ReleaseIfNeededAsync(reserved);
            throw;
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

            if (cartItem.Quantity > settings.MaxQuantityPerItem)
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

    private async Task ReleaseIfNeededAsync(List<OrderItem> reserved)
    {
        if (_unitOfWork.SupportsTransactions || reserved.Count == 0)
            return;

        foreach (var item in reserved)
        {
            var productId = item.ProductId;
            await _products.IncrementAsync(p => p.Id == productId, p => p.StockQuantity, item.Quantity, CancellationToken.None);
        }

        _logger.LogWarning("Released stock for {Count} line(s) after a failed order attempt", reserved.Count);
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
