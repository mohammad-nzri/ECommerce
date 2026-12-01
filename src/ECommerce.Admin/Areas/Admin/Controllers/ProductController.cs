using ECommerce.Admin.Areas.Admin.Models;
using ECommerce.Application.DTOs.Catalog;
using ECommerce.Application.Services;
using ECommerce.Domain.Exceptions;
using ECommerce.Domain.Security;
using ECommerce.SharedKernel.Paging;
using ECommerce.Web.Common.Security;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace ECommerce.Admin.Areas.Admin.Controllers;

[PermissionAuthorize(Permissions.ManageCatalog)]
public sealed class ProductController : BaseAdminController
{
    private const string TabStrip = "product-edit";
    private const int PageSize = 20;

    private static readonly Dictionary<string, string> RequestToModel = new() { ["Tags"] = nameof(ProductModel.TagsText) };

    private readonly IProductService _productService;
    private readonly ICategoryService _categoryService;

    public ProductController(IProductService productService, ICategoryService categoryService)
    {
        _productService = productService;
        _categoryService = categoryService;
    }

    public IActionResult Index() => RedirectToAction(nameof(List));

    public async Task<IActionResult> List(string? search, string? categoryId, int page = 1, CancellationToken cancellationToken = default)
    {
        var query = new ProductListQuery
        {
            Search = search,
            CategoryId = categoryId,
            Page = Math.Clamp(page, 1, PagingLimits.MaxPage),
            PageSize = PageSize,
            SortBy = "name",
            SortDirection = "asc",
            IncludeUnpublished = true
        };

        var model = new ProductListModel
        {
            Search = search,
            CategoryId = categoryId,
            Page = query.Page,
            Products = await _productService.SearchAsync(query, includeUnpublished: true, cancellationToken),
            AvailableCategories = await CategoryOptionsAsync(categoryId, cancellationToken)
        };

        return View(model);
    }

    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        var model = new ProductModel();
        model.AvailableCategories = await CategoryOptionsAsync(null, cancellationToken);
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Create(ProductModel model, CancellationToken cancellationToken)
    {
        try
        {
            var created = await _productService.CreateAsync(model.ToRequest(), cancellationToken);
            NotifySuccess($"Product \"{created.Name}\" was created.");
            return RedirectToAction(nameof(Edit), new { id = created.Id, tab = PostedTab(TabStrip) });
        }
        catch (ValidationException ex)
        {
            AddErrors(ex, rename: RequestToModel);
        }
        catch (DomainException ex)
        {
            AddError(ex);
        }

        model.AvailableCategories = await CategoryOptionsAsync(model.CategoryId, cancellationToken);
        return View(model);
    }

    public async Task<IActionResult> Edit(string id, CancellationToken cancellationToken)
    {
        ProductDto product;
        try
        {
            product = await _productService.GetByIdAsync(id, includeUnpublished: true, cancellationToken);
        }
        catch (NotFoundException)
        {
            return NotFound();
        }

        var model = ProductModel.From(product);
        model.AvailableCategories = await CategoryOptionsAsync(model.CategoryId, cancellationToken);
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(string id, ProductModel model, CancellationToken cancellationToken)
    {
        try
        {
            var updated = await _productService.UpdateAsync(id, model.ToRequest(), cancellationToken);
            NotifySuccess($"Product \"{updated.Name}\" was saved.");
            return RedirectToAction(nameof(Edit), new { id, tab = PostedTab(TabStrip) });
        }
        catch (ValidationException ex)
        {
            AddErrors(ex, rename: RequestToModel);
        }
        catch (NotFoundException)
        {
            return NotFound();
        }
        catch (DomainException ex)
        {
            AddError(ex);
        }

        model.Id = id;
        model.AvailableCategories = await CategoryOptionsAsync(model.CategoryId, cancellationToken);
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> AdjustStock(string id, int? stockAdjustment, string? stockAdjustmentReason, CancellationToken cancellationToken)
    {
        try
        {
            var product = await _productService.AdjustStockAsync(id,
                new StockAdjustmentRequest { Delta = stockAdjustment ?? 0, Reason = stockAdjustmentReason }, cancellationToken);
            NotifySuccess($"Stock of \"{product.Name}\" is now {product.StockQuantity}.");
        }
        catch (NotFoundException)
        {
            return NotFound();
        }
        catch (ValidationException)
        {
            NotifyError("Enter a whole number of units other than zero.");
        }
        catch (InsufficientStockException ex)
        {
            NotifyError($"Stock cannot go below zero. Only {ex.Available} unit(s) are left.");
        }

        return RedirectToAction(nameof(Edit), new { id, tab = "inventory" });
    }

    [HttpPost]
    public async Task<IActionResult> Delete(string id, CancellationToken cancellationToken)
    {
        try
        {
            await _productService.DeleteAsync(id, cancellationToken);
            NotifySuccess("The product was deleted.");
        }
        catch (DomainException ex)
        {
            NotifyError(ex.Message);
        }

        return RedirectToAction(nameof(List));
    }

    private async Task<List<SelectListItem>> CategoryOptionsAsync(string? selectedId, CancellationToken cancellationToken)
    {
        var categories = await _categoryService.GetAllAsync(includeUnpublished: true, cancellationToken);
        return categories.Select(c => new SelectListItem(c.Name, c.Id, c.Id == selectedId)).ToList();
    }
}
