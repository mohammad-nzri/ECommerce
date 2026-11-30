using ECommerce.Application.DTOs.Cart;
using ECommerce.Application.Services;
using ECommerce.Domain.Security;
using ECommerce.Web.Common.Security;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.API.Controllers;

/// <summary>
/// The signed-in customer's shopping cart.
/// </summary>
[Route("api/cart")]
[PermissionAuthorize(Permissions.PlaceOrders)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
public sealed class CartController : ApiControllerBase
{
    private readonly ICartService _cartService;

    public CartController(ICartService cartService)
    {
        _cartService = cartService;
    }

    /// <summary>
    /// Returns the cart with current prices, shipping and totals.
    /// </summary>
    /// <remarks>
    /// Prices are always read from the catalog, so the cart reflects price changes. Lines that can no
    /// longer be fulfilled are flagged with <c>isAvailable = false</c> and listed in <c>warnings</c>.
    /// </remarks>
    [HttpGet]
    [ProducesResponseType(typeof(CartDto), StatusCodes.Status200OK)]
    public Task<CartDto> Get(CancellationToken cancellationToken) => _cartService.GetAsync(cancellationToken);

    /// <summary>
    /// Adds a product to the cart, or increases its quantity if it is already there.
    /// </summary>
    /// <response code="404">The product does not exist or is not published.</response>
    /// <response code="409">Not enough stock.</response>
    /// <response code="422">The per-product quantity limit would be exceeded.</response>
    [HttpPost("items")]
    [ProducesResponseType(typeof(CartDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public Task<CartDto> AddItem(AddCartItemRequest request, CancellationToken cancellationToken) =>
        _cartService.AddItemAsync(request, cancellationToken);

    /// <summary>
    /// Sets the quantity of a cart line.
    /// </summary>
    [HttpPut("items/{productId}")]
    [ProducesResponseType(typeof(CartDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public Task<CartDto> UpdateItem(string productId, UpdateCartItemRequest request, CancellationToken cancellationToken) =>
        _cartService.UpdateItemAsync(productId, request, cancellationToken);

    /// <summary>
    /// Removes a line from the cart.
    /// </summary>
    [HttpDelete("items/{productId}")]
    [ProducesResponseType(typeof(CartDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<CartDto> RemoveItem(string productId, CancellationToken cancellationToken) =>
        _cartService.RemoveItemAsync(productId, cancellationToken);

    /// <summary>
    /// Empties the cart.
    /// </summary>
    [HttpDelete]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Clear(CancellationToken cancellationToken)
    {
        await _cartService.ClearAsync(cancellationToken);
        return NoContent();
    }
}
