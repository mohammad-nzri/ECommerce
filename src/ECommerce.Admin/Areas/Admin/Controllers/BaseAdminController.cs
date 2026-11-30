using ECommerce.Domain.Exceptions;
using ECommerce.Domain.Security;
using ECommerce.Web.Common.Security;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.Admin.Areas.Admin.Controllers;

[Area(AdminDefaults.AreaName)]
[Authorize(AuthenticationSchemes = AdminDefaults.AuthenticationScheme)]
[PermissionAuthorize(Permissions.AccessAdminPanel)]
[ApiExplorerSettings(IgnoreApi = true)]
[AutoValidateAntiforgeryToken]
public abstract class BaseAdminController : Controller
{
    public const string SuccessKey = "admin.success";
    public const string ErrorKey = "admin.error";

    protected void NotifySuccess(string message) => TempData[SuccessKey] = message;

    protected void NotifyError(string message) => TempData[ErrorKey] = message;

    /// <summary>
    /// Copies FluentValidation failures into ModelState so they show next to the matching inputs.
    /// </summary>
    protected void AddErrors(ValidationException exception, string? prefix = null, IReadOnlyDictionary<string, string>? rename = null)
    {
        foreach (var error in exception.Errors)
        {
            var property = rename is not null && rename.TryGetValue(error.PropertyName, out var renamed) ? renamed : error.PropertyName;
            ModelState.AddModelError(string.IsNullOrEmpty(prefix) ? property : $"{prefix}.{property}", error.ErrorMessage);
        }
    }

    protected void AddError(DomainException exception)
    {
        var field = exception.Code switch
        {
            "sku_taken" => "Sku",
            "slug_taken" => "Slug",
            "invalid_category" => "CategoryId",
            "invalid_parent" => "ParentCategoryId",
            _ => string.Empty
        };

        ModelState.AddModelError(field, exception.Message);
    }

    /// <summary>
    /// The tab that was open when the form was posted, so a redirect can reopen it.
    /// </summary>
    protected string? PostedTab(string tabStripName) =>
        Request.HasFormContentType ? Request.Form[$"selected-tab-{tabStripName}"].ToString() : null;
}
