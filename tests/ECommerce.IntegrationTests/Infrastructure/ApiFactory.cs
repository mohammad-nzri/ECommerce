using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using MongoDB.Driver;

namespace ECommerce.IntegrationTests.Infrastructure;

/// <summary>
/// Hosts the real application against a database that only this factory uses.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public const string AdminEmail = "admin@test.local";
    public const string AdminPassword = "Admin123!";
    public const string CustomerEmail = "customer@test.local";
    public const string CustomerPassword = "Customer123!";

    private readonly string _connectionString;

    public ApiFactory(string connectionString)
    {
        _connectionString = connectionString;
        DatabaseName = $"ecommerce_test_{Guid.NewGuid():N}";
    }

    public string DatabaseName { get; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        var settings = new Dictionary<string, string?>
        {
            ["Mongo:ConnectionString"] = _connectionString,
            ["Mongo:Database"] = DatabaseName,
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
                // Best effort; the database name is unique so a leftover does not affect other runs.
            }
        }
    }
}
