using ECommerce.Application.DTOs.Orders;
using ECommerce.Domain.Entities;

namespace ECommerce.Application.Mappings;

public static class OrderMappings
{
    public static OrderDto ToDto(this Order order) => new()
    {
        Id = order.Id,
        OrderNumber = order.OrderNumber,
        UserId = order.UserId,
        CustomerEmail = order.CustomerEmail,
        Status = order.Status,
        Items = order.Items.Select(i => new OrderItemDto
        {
            ProductId = i.ProductId,
            ProductName = i.ProductName,
            Sku = i.Sku,
            UnitPrice = i.UnitPrice,
            Quantity = i.Quantity,
            LineTotal = i.LineTotal
        }).ToList(),
        Subtotal = order.Subtotal,
        ShippingFee = order.ShippingFee,
        Total = order.Total,
        Currency = order.Currency,
        ShippingAddress = order.ShippingAddress.ToDto(),
        CustomerNote = order.CustomerNote,
        CreatedOnUtc = order.CreatedOnUtc,
        PaidOnUtc = order.PaidOnUtc,
        ShippedOnUtc = order.ShippedOnUtc,
        DeliveredOnUtc = order.DeliveredOnUtc,
        CancelledOnUtc = order.CancelledOnUtc,
        StatusHistory = order.StatusHistory.Select(h => new OrderStatusChangeDto
        {
            From = h.From,
            To = h.To,
            ChangedOnUtc = h.ChangedOnUtc,
            ChangedBy = h.ChangedBy,
            Note = h.Note
        }).ToList(),
        AllowedNextStatuses = OrderStatusTransitions.NextStatuses(order.Status)
    };

    public static OrderSummaryDto ToSummaryDto(this Order order) => new()
    {
        Id = order.Id,
        OrderNumber = order.OrderNumber,
        CustomerEmail = order.CustomerEmail,
        Status = order.Status,
        ItemCount = order.Items.Sum(i => i.Quantity),
        Total = order.Total,
        Currency = order.Currency,
        CreatedOnUtc = order.CreatedOnUtc
    };

    public static AddressDto ToDto(this Address address) => new()
    {
        FullName = address.FullName,
        Line1 = address.Line1,
        Line2 = address.Line2,
        City = address.City,
        PostalCode = address.PostalCode,
        Country = address.Country,
        Phone = address.Phone
    };

    public static Address ToEntity(this AddressDto dto) => new()
    {
        FullName = dto.FullName.Trim(),
        Line1 = dto.Line1.Trim(),
        Line2 = dto.Line2?.Trim(),
        City = dto.City.Trim(),
        PostalCode = dto.PostalCode.Trim(),
        Country = dto.Country.Trim().ToUpperInvariant(),
        Phone = dto.Phone?.Trim()
    };
}
