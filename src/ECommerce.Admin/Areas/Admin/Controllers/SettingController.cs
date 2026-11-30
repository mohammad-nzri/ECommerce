using ECommerce.Admin.Areas.Admin.Models;
using ECommerce.Application.Interfaces.Configuration;
using ECommerce.Application.Interfaces.Security;
using ECommerce.Domain.Common;
using ECommerce.Domain.Security;
using ECommerce.Domain.Settings;
using ECommerce.Web.Common.Security;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.Admin.Areas.Admin.Controllers;

[PermissionAuthorize(Permissions.ManageSettings)]
public sealed class SettingController : BaseAdminController
{
    private const string TabStrip = "settings";

    private readonly ISettingService _settingService;
    private readonly IPermissionService _permissionService;
    private readonly IServiceProvider _services;

    public SettingController(ISettingService settingService, IPermissionService permissionService, IServiceProvider services)
    {
        _settingService = settingService;
        _permissionService = permissionService;
        _services = services;
    }

    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var model = new SettingsModel
        {
            General = await _settingService.LoadAsync<StoreSettings>(cancellationToken),
            Catalog = await _settingService.LoadAsync<CatalogSettings>(cancellationToken),
            Orders = await _settingService.LoadAsync<OrderSettings>(cancellationToken),
            Security = await _settingService.LoadAsync<SecuritySettings>(cancellationToken),
            Permissions = await _permissionService.GetAllAsync(cancellationToken)
        };

        return View("Settings", model);
    }

    [HttpPost]
    public async Task<IActionResult> Index(SettingsModel model, CancellationToken cancellationToken)
    {
        await ValidateAsync(model.General, nameof(SettingsModel.General), cancellationToken);
        await ValidateAsync(model.Catalog, nameof(SettingsModel.Catalog), cancellationToken);
        await ValidateAsync(model.Orders, nameof(SettingsModel.Orders), cancellationToken);
        await ValidateAsync(model.Security, nameof(SettingsModel.Security), cancellationToken);

        if (!ModelState.IsValid)
        {
            model.Permissions = await _permissionService.GetAllAsync(cancellationToken);
            return View("Settings", model);
        }

        await _settingService.SaveAsync(model.General, cancellationToken);
        await _settingService.SaveAsync(model.Catalog, cancellationToken);
        await _settingService.SaveAsync(model.Orders, cancellationToken);
        await _settingService.SaveAsync(model.Security, cancellationToken);

        NotifySuccess("Settings were saved.");
        return RedirectToAction(nameof(Index), new { tab = PostedTab(TabStrip) });
    }

    private async Task ValidateAsync<T>(T settings, string prefix, CancellationToken cancellationToken) where T : ISettings
    {
        if (_services.GetService(typeof(IValidator<T>)) is not IValidator<T> validator)
            return;

        var result = await validator.ValidateAsync(settings, cancellationToken);
        foreach (var error in result.Errors)
            ModelState.AddModelError($"{prefix}.{error.PropertyName}", error.ErrorMessage);
    }
}
