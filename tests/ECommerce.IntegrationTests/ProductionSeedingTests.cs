using System.Net;
using System.Net.Http.Json;
using ECommerce.IntegrationTests.Infrastructure;
using MongoDB.Bson;
using MongoDB.Driver;

namespace ECommerce.IntegrationTests;

/// <summary>
/// Demo accounts use passwords that are published in the README, so they must never exist in Production.
/// </summary>
public sealed class ProductionSeedingTests : IntegrationTestBase
{
    public ProductionSeedingTests(MongoFixture mongo) : base(mongo)
    {
    }

    [SkippableFact]
    public async Task Production_creates_no_demo_customer_and_demo_passwords_do_not_work()
    {
        SkipWhenMongoIsUnavailable();
        await using var factory = Production(ApiFactory.ProductionSeed());
        using var client = factory.CreateClient();

        var emails = await factory.Collection("users").Find(FilterDefinition<BsonDocument>.Empty)
            .Project(Builders<BsonDocument>.Projection.Include("email")).ToListAsync();
        emails.Select(e => e["email"].AsString).Should().Equal(ApiFactory.AdminEmail);
        (await factory.Collection("categories").CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty))
            .Should().BeGreaterThan(0, "the sample catalog is an explicit opt-in and contains no accounts");

        (await LoginAsync(client, ApiFactory.CustomerEmail, ApiFactory.CustomerPassword)).Should().Be(HttpStatusCode.Unauthorized);
        (await LoginAsync(client, "customer@shop.local", "Customer123!")).Should().Be(HttpStatusCode.Unauthorized);
        (await LoginAsync(client, ApiFactory.AdminEmail, ApiFactory.AdminPassword)).Should().Be(HttpStatusCode.Unauthorized);
        (await LoginAsync(client, ApiFactory.AdminEmail, ApiFactory.ProductionAdminPassword)).Should().Be(HttpStatusCode.OK);
    }

    [SkippableFact]
    public async Task Production_refuses_to_start_with_a_demo_customer_configured()
    {
        SkipWhenMongoIsUnavailable();
        var settings = ApiFactory.ProductionSeed();
        settings["Seed:CustomerEmail"] = ApiFactory.CustomerEmail;
        settings["Seed:CustomerPassword"] = ApiFactory.CustomerPassword;
        await using var factory = Production(settings);

        var start = () => factory.CreateClient();

        start.Should().Throw<Exception>().Where(e => e.ToString().Contains("Seed:CustomerEmail"));
        (await factory.Collection("users").CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty)).Should().Be(0);
    }

    [SkippableTheory]
    [InlineData("Admin123!")]
    [InlineData("Customer123!")]
    [InlineData("short")]
    [InlineData("")]
    public async Task Production_refuses_to_start_with_a_known_or_weak_admin_password(string password)
    {
        SkipWhenMongoIsUnavailable();
        var settings = ApiFactory.ProductionSeed();
        settings["Seed:AdminPassword"] = password;
        await using var factory = Production(settings);

        var start = () => factory.CreateClient();

        start.Should().Throw<Exception>().Where(e => e.ToString().Contains("Seed:AdminPassword"));
        (await factory.Collection("users").CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty)).Should().Be(0);
    }

    private ApiFactory Production(Dictionary<string, string?> settings) =>
        new(Mongo.ConnectionString!, Mongo.CreateDatabaseName(), overrides: settings, environment: "Production");

    private static async Task<HttpStatusCode> LoginAsync(HttpClient client, string email, string password)
    {
        using var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        return response.StatusCode;
    }
}
