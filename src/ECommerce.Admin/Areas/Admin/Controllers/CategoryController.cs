using ECommerce.Admin.Areas.Admin.Models;
using ECommerce.Application.DTOs.Catalog;
using ECommerce.Application.Services;
using ECommerce.Domain.Exceptions;
using ECommerce.Domain.Security;
using ECommerce.Web.Common.Security;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace ECommerce.Admin.Areas.Admin.Controllers;

[PermissionAuthorize(Permissions.ManageCatalog)]
public sealed class CategoryController : BaseAdminController
{
    private const string TabStrip = "category-edit";

    private readonly ICategoryService _categoryService;

    public CategoryController(ICategoryService categoryService)
    {
        _categoryService = categoryService;
    }

    public IActionResult Index() => RedirectToAction(nameof(List));

    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var categories = await _categoryService.GetAllAsync(includeUnpublished: true, cancellationToken);
        return View(categories);
    }

    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        var model = new CategoryModel();
        await PrepareAsync(model, cancellationToken);
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Create(CategoryModel model, CancellationToken cancellationToken)
    {
        try
        {
            var created = await _categoryService.CreateAsync(model.ToRequest(), cancellationToken);
            NotifySuccess($"Category \"{created.Name}\" was created.");
            return RedirectToAction(nameof(Edit), new { id = created.Id, tab = PostedTab(TabStrip) });
        }
        catch (ValidationException ex)
        {
            AddErrors(ex);
        }
        catch (DomainException ex)
        {
            AddError(ex);
        }

        await PrepareAsync(model, cancellationToken);
        return View(model);
    }

    public async Task<IActionResult> Edit(string id, CancellationToken cancellationToken)
    {
        CategoryDto category;
        try
        {
            category = await _categoryService.GetByIdAsync(id, includeUnpublished: true, cancellationToken);
        }
        catch (NotFoundException)
        {
            return NotFound();
        }

        var model = CategoryModel.From(category);
        await PrepareAsync(model, cancellationToken);
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(string id, CategoryModel model, CancellationToken cancellationToken)
    {
        try
        {
            var updated = await _categoryService.UpdateAsync(id, model.ToRequest(), cancellationToken);
            NotifySuccess($"Category \"{updated.Name}\" was saved.");
            return RedirectToAction(nameof(Edit), new { id, tab = PostedTab(TabStrip) });
        }
        catch (ValidationException ex)
        {
            AddErrors(ex);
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
        await PrepareAsync(model, cancellationToken);
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Delete(string id, CancellationToken cancellationToken)
    {
        try
        {
            await _categoryService.DeleteAsync(id, cancellationToken);
            NotifySuccess("The category was deleted.");
            return RedirectToAction(nameof(List));
        }
        catch (DomainException ex)
        {
            NotifyError(ex.Message);
            return RedirectToAction(nameof(Edit), new { id });
        }
    }

    private async Task PrepareAsync(CategoryModel model, CancellationToken cancellationToken)
    {
        var categories = await _categoryService.GetAllAsync(includeUnpublished: true, cancellationToken);
        model.AvailableParents = categories
            .Where(c => c.Id != model.Id)
            .Select(c => new SelectListItem(c.Name, c.Id, c.Id == model.ParentCategoryId))
            .ToList();
    }
}
