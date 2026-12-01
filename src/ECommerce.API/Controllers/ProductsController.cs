using ECommerce.Application.DTOs.Catalog;
using ECommerce.Application.DTOs.Common;
using ECommerce.Application.Interfaces.Security;
using ECommerce.Application.Services;
using ECommerce.Domain.Security;
using ECommerce.Web.Common.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.API.Controllers;

/// <summary>
/// The product catalog.
/// </summary>
[Route("api/products")]
public sealed class ProductsController : ApiControllerBase
{
    private readonly IProductService _productService;
    private readonly IPermissionService _permissionService;

    public ProductsController(IProductService productService, IPermissionService permissionService)
    {
        _productService = productService;
        _permissionService = permissionService;
    }

    /// <summary>
    /// Searches, filters, sorts and pages the catalog.
    /// </summary>
    /// <remarks>
    /// Example: <c>GET /api/products?search=coffee&amp;sortBy=price&amp;sortDirection=asc&amp;page=1&amp;pageSize=10</c>
    /// </remarks>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(PagedResponse<ProductSummaryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<PagedResponse<ProductSummaryDto>> Search([FromQuery] ProductListQuery query, CancellationToken cancellationToken)
    {
        var canManage = query.IncludeUnpublished && await _permissionService.AuthorizeAsync(Permissions.ManageCatalog, cancellationToken);
        var page = await _productService.SearchAsync(query, canManage, cancellationToken);
        return PagedResponse<ProductSummaryDto>.From(page);
    }

    /// <summary>
    /// Gets product details.
    /// </summary>
    [HttpGet("{id}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ProductDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ProductDto> GetById(string id, CancellationToken cancellationToken)
    {
        var canManage = await _permissionService.AuthorizeAsync(Permissions.ManageCatalog, cancellationToken);
        return await _productService.GetByIdAsync(id, canManage, cancellationToken);
    }

    /// <summary>
    /// Creates a product. Requires the ManageCatalog permission.
    /// </summary>
    [HttpPost]
    [PermissionAuthorize(Permissions.ManageCatalog)]
    [ProducesResponseType(typeof(ProductDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ProductDto>> Create(ProductRequest request, CancellationToken cancellationToken)
    {
        var product = await _productService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = product.Id }, product);
    }

    /// <summary>
    /// Updates a product's catalog details. The stock level is not changed here; use the
    /// stock-adjustments endpoint. Requires the ManageCatalog permission.
    /// </summary>
    [HttpPut("{id}")]
    [PermissionAuthorize(Permissions.ManageCatalog)]
    [ProducesResponseType(typeof(ProductDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public Task<ProductDto> Update(string id, ProductRequest request, CancellationToken cancellationToken) =>
        _productService.UpdateAsync(id, request, cancellationToken);

    /// <summary>
    /// Adds (positive delta) or removes (negative delta) stock atomically. Fails with 409 when the
    /// change would take the stock below zero. Requires the ManageCatalog permission.
    /// </summary>
    [HttpPost("{id}/stock-adjustments")]
    [PermissionAuthorize(Permissions.ManageCatalog)]
    [ProducesResponseType(typeof(ProductDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public Task<ProductDto> AdjustStock(string id, StockAdjustmentRequest request, CancellationToken cancellationToken) =>
        _productService.AdjustStockAsync(id, request, cancellationToken);

    /// <summary>
    /// Deletes a product. Existing orders keep their copy of the product data.
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionAuthorize(Permissions.ManageCatalog)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(string id, CancellationToken cancellationToken)
    {
        await _productService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
