using System.Linq.Expressions;
using ECommerce.Application.DTOs.Orders;
using ECommerce.Application.Interfaces.Persistence;
using ECommerce.Application.Mappings;
using ECommerce.Domain.Entities;
using ECommerce.SharedKernel.Mediator;
using ECommerce.SharedKernel.Paging;
using FluentValidation;

namespace ECommerce.Application.Orders.Queries;

public sealed record GetOrdersQuery(OrderListQuery Filter, string RequestedBy, bool CanManageOrders)
    : IRequest<PagedResult<OrderSummaryDto>>;

public sealed class GetOrdersQueryHandler : IRequestHandler<GetOrdersQuery, PagedResult<OrderSummaryDto>>
{
    private readonly IRepository<Order> _orders;
    private readonly IValidator<OrderListQuery> _validator;

    public GetOrdersQueryHandler(IRepository<Order> orders, IValidator<OrderListQuery> validator)
    {
        _orders = orders;
        _validator = validator;
    }

    public async Task<PagedResult<OrderSummaryDto>> Handle(GetOrdersQuery query, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(query.Filter, cancellationToken);

        var userId = query.CanManageOrders ? query.Filter.UserId : query.RequestedBy;
        var status = query.Filter.Status;

        Expression<Func<Order, bool>> filter = (userId, status) switch
        {
            (null or "", null) => _ => true,
            (null or "", { } s) => o => o.Status == s,
            ({ } u, null) => o => o.UserId == u,
            ({ } u, { } s) => o => o.UserId == u && o.Status == s
        };

        var page = await _orders.GetPagedAsync(filter, o => o.CreatedOnUtc, descending: true,
            query.Filter.Page, query.Filter.PageSize, cancellationToken);

        return page.Map(o => o.ToSummaryDto());
    }
}
