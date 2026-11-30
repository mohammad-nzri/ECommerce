using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ECommerce.IntegrationTests.Infrastructure;

[Collection(MongoCollection.Name)]
public abstract class IntegrationTestBase : IAsyncLifetime
{
    protected static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly MongoFixture _mongo;
    private ApiFactory? _factory;

    protected IntegrationTestBase(MongoFixture mongo)
    {
        _mongo = mongo;
    }

    protected ApiFactory Factory => _factory ?? throw new InvalidOperationException("MongoDB is not available.");

    public Task InitializeAsync()
    {
        if (_mongo.IsAvailable)
            _factory = new ApiFactory(_mongo.ConnectionString!);
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        if (_factory is not null)
            await _factory.DisposeAsync();
    }

    protected void SkipWhenMongoIsUnavailable() => Skip.IfNot(_mongo.IsAvailable, _mongo.SkipReason);

    protected HttpClient CreateClient(string? accessToken = null)
    {
        var client = Factory.CreateClient();
        if (accessToken is not null)
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }

    protected async Task<AuthResult> LoginAsync(string email, string password)
    {
        using var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<AuthResult>(Json))!;
    }

    protected async Task<AuthResult> RegisterAsync(string? email = null)
    {
        using var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/register", new
        {
            email = email ?? $"user-{Guid.NewGuid():N}@example.com",
            password = "Passw0rd!",
            fullName = "Test Customer"
        });
        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<AuthResult>(Json))!;
    }

    protected static async Task<T> ReadAsync<T>(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<T>(Json))!;

    protected static async Task<string?> ProblemCodeAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.TryGetProperty("code", out var code) ? code.GetString() : null;
    }

    protected static object Address() => new
    {
        fullName = "Jane Doe",
        line1 = "1 Main Street",
        city = "Berlin",
        postalCode = "10115",
        country = "DE"
    };
}

public sealed record AuthResult(string AccessToken, string RefreshToken, UserResult User);

public sealed record UserResult(string Id, string Email, string Role);

public sealed record PagedResult<T>(List<T> Items, int Page, int PageSize, long TotalCount, int TotalPages);

public sealed record ProductResult(string Id, string Name, string Sku, decimal Price, int StockQuantity, string CategoryId);

public sealed record CategoryResult(string Id, string Name, string Slug);

public sealed record OrderItemResult(string ProductId, decimal UnitPrice, int Quantity, decimal LineTotal);

public sealed record OrderResult(string Id, string OrderNumber, string Status, List<OrderItemResult> Items, decimal Subtotal, decimal Total, List<string> AllowedNextStatuses);
