using ECommerce.Application.DTOs.Catalog;
using ECommerce.Application.DTOs.Orders;
using ECommerce.Domain.Enums;
using ECommerce.SharedKernel.Paging;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace ECommerce.Admin.Areas.Admin.Models;

public sealed class ProductListModel
{
    public string? Search { get; set; }

    public string? CategoryId { get; set; }

    public int Page { get; set; } = 1;

    public PagedResult<ProductSummaryDto> Products { get; set; } = PagedResult<ProductSummaryDto>.Empty(1, 20);

    public List<SelectListItem> AvailableCategories { get; set; } = [];
}

public sealed class OrderListModel
{
    public OrderStatus? Status { get; set; }

    public int Page { get; set; } = 1;

    public PagedResult<OrderSummaryDto> Orders { get; set; } = PagedResult<OrderSummaryDto>.Empty(1, 20);
}

public sealed class ChangeStatusModel
{
    public OrderStatus Status { get; set; }

    public string? Note { get; set; }
}

public sealed class PagerModel
{
    public required int Page { get; init; }

    public required int TotalPages { get; init; }

    public required Func<int, string> UrlFor { get; init; }
}
