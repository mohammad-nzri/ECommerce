using ECommerce.Domain.Common;
using ECommerce.SharedKernel.Mediator;

namespace ECommerce.Domain.Events;

public sealed record EntityInserted<T>(T Entity) : INotification where T : BaseEntity;

public sealed record EntityUpdated<T>(T Entity) : INotification where T : BaseEntity;

public sealed record EntityDeleted<T>(T Entity) : INotification where T : BaseEntity;
