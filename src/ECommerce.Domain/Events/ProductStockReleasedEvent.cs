using ECommerce.SharedKernel.Mediator;

namespace ECommerce.Domain.Events;

/// <summary>
/// Stock reserved for an order that could not be completed was put back.
/// </summary>
public sealed record ProductStockReleasedEvent(IReadOnlyCollection<string> ProductIds) : INotification;
