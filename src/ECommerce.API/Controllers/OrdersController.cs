using ECommerce.Application.DTOs.Common;
using ECommerce.Application.DTOs.Orders;
using ECommerce.Application.Interfaces.Security;
using ECommerce.Application.Orders.Commands;
using ECommerce.Application.Orders.Queries;
using ECommerce.Domain.Security;
using ECommerce.SharedKernel.Mediator;
using ECommerce.Web.Common.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.API.Controllers;

/// <summary>
/// Checkout and order management.
/// </summary>
[Route("api/orders")]
[Authorize]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
public sealed class OrdersController : ApiControllerBase
{
    public const string IdempotencyHeader = "Idempotency-Key";
    public const string ReplayHeader = "Idempotent-Replayed";

    private readonly IMediator _mediator;
    private readonly ICurrentUser _currentUser;
    private readonly IPermissionService _permissionService;

    public OrdersController(IMediator mediator, ICurrentUser currentUser, IPermissionService permissionService)
    {
        _mediator = mediator;
        _currentUser = currentUser;
        _permissionService = permissionService;
    }

    /// <summary>
    /// Places an order for everything in the cart.
    /// </summary>
    /// <remarks>
    /// Send a unique <c>Idempotency-Key</c> header (a UUID works well). Retrying with the same key returns
    /// the order created by the first attempt with <c>200 OK</c> and an <c>Idempotent-Replayed: true</c>
    /// header instead of creating a second order. Reusing a key with a different body returns 409.
    ///
    /// Unit prices are copied into the order, and stock is reserved atomically: if any line can't be
    /// fulfilled, nothing is reserved and the cart is left untouched.
    /// </remarks>
    /// <param name="idempotencyKey">Client-generated key, at most 64 characters.</param>
    /// <param name="request">Shipping address and an optional note.</param>
    /// <param name="cancellationToken">Request cancellation.</param>
    /// <response code="201">Order created.</response>
    /// <response code="200">Replay of an earlier request with the same key.</response>
    /// <response code="409">Not enough stock, or the key was reused with a different body.</response>
    /// <response code="422">Empty cart, unavailable product or minimum order total not reached.</response>
    [HttpPost]
    [PermissionAuthorize(Permissions.PlaceOrders)]
    [ProducesResponseType(typeof(OrderDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(OrderDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<OrderDto>> Place(
        [FromHeader(Name = IdempotencyHeader)] string? idempotencyKey,
        PlaceOrderRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(
            new PlaceOrderCommand(_currentUser.RequireUserId(), _currentUser.Email ?? string.Empty, idempotencyKey?.Trim() ?? string.Empty, request),
            cancellationToken);

        if (result.IsReplay)
        {
            Response.Headers[ReplayHeader] = "true";
            return Ok(result.Order);
        }

        return CreatedAtAction(nameof(GetById), new { id = result.Order.Id }, result.Order);
    }

    /// <summary>
    /// Lists orders, newest first.
    /// </summary>
    /// <remarks>
    /// Customers see their own orders. Staff with the ManageOrders permission see every order and can
    /// filter by <c>userId</c>.
    /// </remarks>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResponse<OrderSummaryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<PagedResponse<OrderSummaryDto>> List([FromQuery] OrderListQuery query, CancellationToken cancellationToken)
    {
        var canManage = await _permissionService.AuthorizeAsync(Permissions.ManageOrders, cancellationToken);
        var page = await _mediator.Send(new GetOrdersQuery(query, _currentUser.RequireUserId(), canManage), cancellationToken);
        return PagedResponse<OrderSummaryDto>.From(page);
    }

    /// <summary>
    /// Gets an order with its lines and status history.
    /// </summary>
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(OrderDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<OrderDto> GetById(string id, CancellationToken cancellationToken)
    {
        var canManage = await _permissionService.AuthorizeAsync(Permissions.ManageOrders, cancellationToken);
        return await _mediator.Send(new GetOrderByIdQuery(id, _currentUser.RequireUserId(), canManage), cancellationToken);
    }

    /// <summary>
    /// Moves an order to another status. Requires the ManageOrders permission.
    /// </summary>
    /// <remarks>
    /// Allowed transitions: Pending → Paid | Cancelled, Paid → Shipped | Cancelled, Shipped → Delivered.
    /// Cancelling returns the reserved stock to the catalog.
    /// </remarks>
    /// <response code="422">The transition is not allowed from the current status.</response>
    [HttpPatch("{id}/status")]
    [PermissionAuthorize(Permissions.ManageOrders)]
    [ProducesResponseType(typeof(OrderDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public Task<OrderDto> ChangeStatus(string id, ChangeOrderStatusRequest request, CancellationToken cancellationToken) =>
        _mediator.Send(new ChangeOrderStatusCommand(id, request.Status, request.Note, _currentUser.Email ?? _currentUser.RequireUserId()), cancellationToken);

    /// <summary>
    /// Cancels one of the caller's own orders.
    /// </summary>
    /// <remarks>
    /// Pending orders can always be cancelled. Paid orders can be cancelled within the window set in the
    /// order settings. Shipped and delivered orders cannot be cancelled.
    /// </remarks>
    [HttpPost("{id}/cancel")]
    [PermissionAuthorize(Permissions.PlaceOrders)]
    [ProducesResponseType(typeof(OrderDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public Task<OrderDto> Cancel(string id, CancelOrderRequest? request, CancellationToken cancellationToken) =>
        _mediator.Send(new CancelOrderCommand(id, _currentUser.RequireUserId(), _currentUser.Email ?? string.Empty, request?.Reason), cancellationToken);
}
