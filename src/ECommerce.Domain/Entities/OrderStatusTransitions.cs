using ECommerce.Domain.Enums;

namespace ECommerce.Domain.Entities;

/// <summary>
/// The order state machine. Anything not listed here is rejected.
/// </summary>
/// <remarks>
/// Pending -> Paid -> Shipped -> Delivered, with Cancelled reachable from Pending and Paid only.
/// Delivered and Cancelled are terminal.
/// </remarks>
public static class OrderStatusTransitions
{
    private static readonly Dictionary<OrderStatus, OrderStatus[]> Allowed = new()
    {
        [OrderStatus.Pending] = [OrderStatus.Paid, OrderStatus.Cancelled],
        [OrderStatus.Paid] = [OrderStatus.Shipped, OrderStatus.Cancelled],
        [OrderStatus.Shipped] = [OrderStatus.Delivered],
        [OrderStatus.Delivered] = [],
        [OrderStatus.Cancelled] = []
    };

    public static bool CanTransition(OrderStatus from, OrderStatus to) =>
        Allowed.TryGetValue(from, out var targets) && targets.Contains(to);

    public static IReadOnlyList<OrderStatus> NextStatuses(OrderStatus from) =>
        Allowed.TryGetValue(from, out var targets) ? targets : [];

    public static bool IsTerminal(OrderStatus status) => NextStatuses(status).Count == 0;
}
