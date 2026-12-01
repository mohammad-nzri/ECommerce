using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using MongoDB.Bson;
using MongoDB.Driver;

namespace ECommerce.IntegrationTests.Infrastructure;

/// <summary>
/// Hosts the real application against a database that only this factory uses. The database is
/// created on first start (migrations + seed) and dropped on dispose.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public const string AdminEmail = "admin@test.local";
    public const string AdminPassword = "Admin123!";
    public const string CustomerEmail = "customer@test.local";
    public const string CustomerPassword = "Customer123!";
    public const string ProductionAdminPassword = "Prod-Admin-Passw0rd-2026";

    /// <summary>
    /// Seed settings a Production start accepts: a strong admin password and no demo customer.
    /// </summary>
    public static Dictionary<string, string?> ProductionSeed() => new()
    {
        ["Seed:AdminPassword"] = ProductionAdminPassword,
        ["Seed:CustomerEmail"] = "",
        ["Seed:CustomerPassword"] = ""
    };

    private readonly string _connectionString;
    private readonly bool _useTransactions;
    private readonly IReadOnlyDictionary<string, string?> _overrides;
    private readonly string _environment;

    public ApiFactory(string connectionString, string databaseName, bool useTransactions = true,
        IReadOnlyDictionary<string, string?>? overrides = null, string environment = "Testing")
    {
        _connectionString = connectionString;
        _useTransactions = useTransactions;
        _overrides = overrides ?? new Dictionary<string, string?>();
        _environment = environment;
        DatabaseName = databaseName;
    }

    public string DatabaseName { get; }

    /// <summary>
    /// Direct access to the test database, for assertions on what was actually stored.
    /// </summary>
    public IMongoDatabase Database => new MongoClient(_connectionString).GetDatabase(DatabaseName);

    public IMongoCollection<BsonDocument> Collection(string name) => Database.GetCollection<BsonDocument>(name);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(_environment);

        var settings = new Dictionary<string, string?>
        {
            ["Mongo:ConnectionString"] = _connectionString,
            ["Mongo:Database"] = DatabaseName,
            ["Mongo:UseTransactions"] = _useTransactions ? "true" : "false",
            ["Jwt:SigningKey"] = "integration-tests-signing-key-0123456789abcdef",
            ["Seed:InitializeDatabase"] = "true",
            ["Seed:SampleData"] = "true",
            ["Seed:AdminEmail"] = AdminEmail,
            ["Seed:AdminPassword"] = AdminPassword,
            ["Seed:CustomerEmail"] = CustomerEmail,
            ["Seed:CustomerPassword"] = CustomerPassword,
            ["RateLimiting:AuthPermitLimit"] = "1000",
            ["Serilog:MinimumLevel:Default"] = "Warning",
            ["Serilog:WriteTo:1:Args:path"] = Path.Combine(Path.GetTempPath(), "ecommerce-tests", "log-.log")
        };

        foreach (var (key, value) in _overrides)
            settings[key] = value;

        foreach (var (key, value) in settings)
            builder.UseSetting(key, value);

        builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(settings));
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing)
        {
            try
            {
                new MongoClient(_connectionString).DropDatabase(DatabaseName);
            }
            catch (MongoException)
            {
                // MongoFixture removes anything left over at the end of the run.
            }
        }
    }
}
