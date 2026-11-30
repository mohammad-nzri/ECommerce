using ECommerce.Application.DTOs.Catalog;
using ECommerce.Application.Services;
using ECommerce.Domain.Security;
using ECommerce.Web.Common.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.API.Controllers;

/// <summary>
/// Product categories.
/// </summary>
[Route("api/categories")]
public sealed class CategoriesController : ApiControllerBase
{
    private readonly ICategoryService _categoryService;

    public CategoriesController(ICategoryService categoryService)
    {
        _categoryService = categoryService;
    }

    /// <summary>
    /// Lists published categories ordered by display order.
    /// </summary>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<CategoryDto>), StatusCodes.Status200OK)]
    public Task<IReadOnlyList<CategoryDto>> GetAll(CancellationToken cancellationToken) =>
        _categoryService.GetAllAsync(includeUnpublished: false, cancellationToken);

    /// <summary>
    /// Gets a published category.
    /// </summary>
    [HttpGet("{id}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(CategoryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<CategoryDto> GetById(string id, CancellationToken cancellationToken) =>
        _categoryService.GetByIdAsync(id, includeUnpublished: false, cancellationToken);

    /// <summary>
    /// Creates a category. Requires the ManageCatalog permission.
    /// </summary>
    [HttpPost]
    [PermissionAuthorize(Permissions.ManageCatalog)]
    [ProducesResponseType(typeof(CategoryDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CategoryDto>> Create(CategoryRequest request, CancellationToken cancellationToken)
    {
        var category = await _categoryService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = category.Id }, category);
    }

    /// <summary>
    /// Updates a category. Requires the ManageCatalog permission.
    /// </summary>
    [HttpPut("{id}")]
    [PermissionAuthorize(Permissions.ManageCatalog)]
    [ProducesResponseType(typeof(CategoryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<CategoryDto> Update(string id, CategoryRequest request, CancellationToken cancellationToken) =>
        _categoryService.UpdateAsync(id, request, cancellationToken);

    /// <summary>
    /// Deletes an empty category. Requires the ManageCatalog permission.
    /// </summary>
    /// <response code="409">The category still has products or subcategories.</response>
    [HttpDelete("{id}")]
    [PermissionAuthorize(Permissions.ManageCatalog)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(string id, CancellationToken cancellationToken)
    {
        await _categoryService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
