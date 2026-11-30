using ECommerce.Domain.Entities;
using ECommerce.Domain.Enums;
using ECommerce.SharedKernel.Mediator;

namespace ECommerce.Domain.Events;

public sealed record OrderStatusChangedEvent(Order Order, OrderStatus PreviousStatus) : INotification;
