using ECommerce.Application.Interfaces.Configuration;
using ECommerce.Application.Interfaces.Persistence;
using ECommerce.Application.Interfaces.Security;
using ECommerce.Domain.Common;
using ECommerce.Domain.Enums;

namespace ECommerce.UnitTests.Fakes;

public sealed class FakeTimeProvider : TimeProvider
{
    private DateTimeOffset _now;

    public FakeTimeProvider(DateTimeOffset? now = null)
    {
        _now = now ?? new DateTimeOffset(2026, 11, 30, 10, 0, 0, TimeSpan.Zero);
    }

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now = _now.Add(by);
}

public sealed class FakeSettingService : ISettingService
{
    private readonly Dictionary<Type, object> _settings = new();

    public T Get<T>() where T : class, ISettings, new()
    {
        if (!_settings.TryGetValue(typeof(T), out var value))
            _settings[typeof(T)] = value = new T();
        return (T)value;
    }

    public Task<T> LoadAsync<T>(CancellationToken cancellationToken = default) where T : class, ISettings, new() =>
        Task.FromResult(Get<T>());

    public Task SaveAsync<T>(T settings, CancellationToken cancellationToken = default) where T : class, ISettings, new()
    {
        _settings[typeof(T)] = settings;
        return Task.CompletedTask;
    }
}

public sealed class FakeCurrentUser : ICurrentUser
{
    public bool IsAuthenticated => UserId is not null;

    public string? UserId { get; set; } = "user-1";

    public string? Email { get; set; } = "customer@example.com";

    public UserRole? Role { get; set; } = UserRole.Customer;

    public string? IpAddress { get; set; } = "127.0.0.1";
}

/// <summary>
/// Runs work directly. With <see cref="SupportsTransactions"/> false it behaves like a standalone server,
/// which is the path where callers must compensate on failure.
/// </summary>
public sealed class FakeUnitOfWork : IUnitOfWork
{
    public bool SupportsTransactions { get; set; }

    public Task<TResult> ExecuteAsync<TResult>(Func<CancellationToken, Task<TResult>> work, CancellationToken cancellationToken = default) =>
        work(cancellationToken);
}
