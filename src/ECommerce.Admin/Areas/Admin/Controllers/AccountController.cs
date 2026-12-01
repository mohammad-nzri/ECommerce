using System.Security.Claims;
using ECommerce.Admin.Areas.Admin.Models;
using ECommerce.Application.DTOs.Auth;
using ECommerce.Application.Interfaces.Security;
using ECommerce.Application.Services;
using ECommerce.Domain.Exceptions;
using ECommerce.Domain.Security;
using ECommerce.Web.Common.Security;
using FluentValidation;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ECommerce.Admin.Areas.Admin.Controllers;

public sealed class AccountController : BaseAdminController
{
    private readonly IAuthService _authService;
    private readonly IPermissionService _permissionService;

    public AccountController(IAuthService authService, IPermissionService permissionService)
    {
        _authService = authService;
        _permissionService = permissionService;
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true && User.Identity.AuthenticationType == AdminDefaults.AuthenticationScheme)
            return RedirectToAction("Index", "Home");

        return View(new LoginModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<IActionResult> Login(LoginModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
            return View(model);

        UserDto user;
        try
        {
            user = await _authService.ValidateCredentialsAsync(new LoginRequest { Email = model.Email, Password = model.Password }, cancellationToken);
        }
        catch (AuthenticationFailedException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(model);
        }
        catch (ValidationException ex)
        {
            AddErrors(ex);
            return View(model);
        }

        if (!await _permissionService.AuthorizeAsync(Permissions.AccessAdminPanel, user.Role.ToString(), cancellationToken))
        {
            ModelState.AddModelError(string.Empty, "This account is not allowed to use the admin panel.");
            return View(model);
        }

        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, user.Id),
            new Claim(ClaimTypes.Email, user.Email),
            new Claim(ClaimTypes.Name, user.FullName),
            new Claim(ClaimTypes.Role, user.Role.ToString())
        ], AdminDefaults.AuthenticationScheme);

        await HttpContext.SignInAsync(AdminDefaults.AuthenticationScheme, new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = false });

        return Url.IsLocalUrl(model.ReturnUrl) ? LocalRedirect(model.ReturnUrl) : RedirectToAction("Index", "Home");
    }

    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(AdminDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult AccessDenied() => View();
}
