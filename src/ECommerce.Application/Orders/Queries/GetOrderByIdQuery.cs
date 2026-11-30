using ECommerce.Application.DTOs.Orders;
using ECommerce.Application.Interfaces.Persistence;
using ECommerce.Application.Mappings;
using ECommerce.Domain.Entities;
using ECommerce.Domain.Exceptions;
using ECommerce.SharedKernel.Mediator;

namespace ECommerce.Application.Orders.Queries;

/// <param name="OrderId">Order to load.</param>
/// <param name="RequestedBy">Caller id. Customers only see their own orders.</param>
/// <param name="CanManageOrders">True for staff, who can see any order.</param>
public sealed record GetOrderByIdQuery(string OrderId, string RequestedBy, bool CanManageOrders) : IRequest<OrderDto>;

public sealed class GetOrderByIdQueryHandler : IRequestHandler<GetOrderByIdQuery, OrderDto>
{
    private readonly IRepository<Order> _orders;

    public GetOrderByIdQueryHandler(IRepository<Order> orders)
    {
        _orders = orders;
    }

    public async Task<OrderDto> Handle(GetOrderByIdQuery query, CancellationToken cancellationToken)
    {
        var order = await _orders.GetByIdAsync(query.OrderId, cancellationToken);

        // Someone else's order is reported as missing rather than forbidden, so ids can't be probed.
        if (order is null || (!query.CanManageOrders && order.UserId != query.RequestedBy))
            throw new NotFoundException(nameof(Order), query.OrderId);

        return order.ToDto();
    }
}
