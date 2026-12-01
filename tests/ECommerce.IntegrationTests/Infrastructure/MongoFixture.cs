using System.Globalization;
using MongoDB.Driver;
using Testcontainers.MongoDb;

namespace ECommerce.IntegrationTests.Infrastructure;

/// <summary>
/// Supplies a MongoDB server for the tests.
/// </summary>
/// <remarks>
/// Order of preference: the <c>ECOMMERCE_TEST_MONGO</c> environment variable, then a throwaway
/// replica-set container through Testcontainers. When neither is available the tests are skipped,
/// unless <c>ECOMMERCE_REQUIRE_MONGO=1</c> or <c>CI=true</c> is set: then they fail, so a CI run can
/// never go green without having exercised the database.
/// <para>
/// Every database created during a run starts with <see cref="RunPrefix"/>. Each factory drops its own
/// database when it is disposed; whatever is left (for example after a crashed test) is dropped when
/// the run ends.
/// </para>
/// </remarks>
public sealed class MongoFixture : IAsyncLifetime
{
    public const string ConnectionStringVariable = "ECOMMERCE_TEST_MONGO";
    public const string RequireVariable = "ECOMMERCE_REQUIRE_MONGO";

    private MongoDbContainer? _container;

    public string? ConnectionString { get; private set; }

    public string? SkipReason { get; private set; }

    public bool IsAvailable => ConnectionString is not null;

    /// <summary>
    /// True when missing MongoDB (or missing transaction support) must fail the run instead of
    /// skipping tests.
    /// </summary>
    public static bool IsRequired =>
        IsSet(Environment.GetEnvironmentVariable(RequireVariable)) || IsSet(Environment.GetEnvironmentVariable("CI"));

    private static bool IsSet(string? value) =>
        value is not null && (value == "1" || value.Equals("true", StringComparison.OrdinalIgnoreCase));

    public string RunPrefix { get; } = string.Create(CultureInfo.InvariantCulture,
        $"ecommerce_test_{DateTime.UtcNow:yyyyMMddHHmmss}_{Guid.NewGuid().ToString("N")[..6]}");

    public string CreateDatabaseName() => $"{RunPrefix}_{Guid.NewGuid().ToString("N")[..12]}";

    public IMongoClient CreateClient() => new MongoClient(ConnectionString);

    public async Task<IReadOnlyList<string>> ListRunDatabasesAsync()
    {
        var names = await (await CreateClient().ListDatabaseNamesAsync()).ToListAsync();
        return names.Where(n => n.StartsWith(RunPrefix, StringComparison.Ordinal)).ToList();
    }

    public async Task InitializeAsync()
    {
        var configured = Environment.GetEnvironmentVariable(ConnectionStringVariable);
        if (!string.IsNullOrWhiteSpace(configured))
        {
            ConnectionString = configured;
            return;
        }

        try
        {
            _container = new MongoDbBuilder()
                .WithImage("mongo:7.0")
                .WithReplicaSet()
                .Build();

            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
            await _container.StartAsync(timeout.Token);
            ConnectionString = _container.GetConnectionString();
        }
        catch (Exception ex)
        {
            SkipReason = $"MongoDB is not available. Set {ConnectionStringVariable} or start Docker. ({ex.GetType().Name}: {ex.Message})";
            ConnectionString = null;
        }
    }

    public async Task DisposeAsync()
    {
        if (IsAvailable)
        {
            try
            {
                var client = CreateClient();
                foreach (var name in await ListRunDatabasesAsync())
                    await client.DropDatabaseAsync(name);
            }
            catch (MongoException)
            {
                // The server may already be gone; leftovers carry the run prefix and are easy to spot.
            }
        }

        if (_container is not null)
            await _container.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class MongoCollection : ICollectionFixture<MongoFixture>
{
    public const string Name = "mongo";
}
