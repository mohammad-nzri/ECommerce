using ECommerce.Domain.Entities;
using ECommerce.SharedKernel.Mediator;

namespace ECommerce.Domain.Events;

public sealed record OrderPlacedEvent(Order Order) : INotification;
