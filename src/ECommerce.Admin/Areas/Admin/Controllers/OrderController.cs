using ECommerce.Admin.Areas.Admin.Models;
using ECommerce.Application.DTOs.Orders;
using ECommerce.Application.Interfaces.Security;
using ECommerce.Application.Orders.Commands;
using ECommerce.Application.Orders.Queries;
using ECommerce.Domain.Enums;
using ECommerce.Domain.Exceptions;
using ECommerce.Domain.Security;
using ECommerce.SharedKernel.Mediator;
using ECommerce.SharedKernel.Paging;
using ECommerce.Web.Common.Security;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.Admin.Areas.Admin.Controllers;

[PermissionAuthorize(Permissions.ManageOrders)]
public sealed class OrderController : BaseAdminController
{
    private const int PageSize = 20;

    private readonly IMediator _mediator;
    private readonly ICurrentUser _currentUser;

    public OrderController(IMediator mediator, ICurrentUser currentUser)
    {
        _mediator = mediator;
        _currentUser = currentUser;
    }

    public IActionResult Index() => RedirectToAction(nameof(List));

    public async Task<IActionResult> List(OrderStatus? status, int page = 1, CancellationToken cancellationToken = default)
    {
        var filter = new OrderListQuery { Status = status, Page = Math.Clamp(page, 1, PagingLimits.MaxPage), PageSize = PageSize };
        var orders = await _mediator.Send(new GetOrdersQuery(filter, _currentUser.RequireUserId(), CanManageOrders: true), cancellationToken);

        return View(new OrderListModel { Status = status, Page = filter.Page, Orders = orders });
    }

    public async Task<IActionResult> Details(string id, CancellationToken cancellationToken)
    {
        try
        {
            var order = await _mediator.Send(new GetOrderByIdQuery(id, _currentUser.RequireUserId(), CanManageOrders: true), cancellationToken);
            return View(order);
        }
        catch (NotFoundException)
        {
            return NotFound();
        }
    }

    [HttpPost]
    public async Task<IActionResult> ChangeStatus(string id, ChangeStatusModel model, CancellationToken cancellationToken)
    {
        try
        {
            var changedBy = _currentUser.Email ?? _currentUser.RequireUserId();
            var order = await _mediator.Send(new ChangeOrderStatusCommand(id, model.Status, model.Note, changedBy), cancellationToken);
            NotifySuccess($"Order {order.OrderNumber} is now {order.Status}.");
        }
        catch (DomainException ex)
        {
            NotifyError(ex.Message);
        }

        return RedirectToAction(nameof(Details), new { id, tab = "history" });
    }
}
