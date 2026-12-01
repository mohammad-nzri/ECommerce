using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using MongoDB.Bson;
using MongoDB.Driver;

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

    protected MongoFixture Mongo => _mongo;

    /// <summary>
    /// Override to run a test class against a server without multi-document transactions, which
    /// exercises the compensation path.
    /// </summary>
    protected virtual bool UseTransactions => true;

    public Task InitializeAsync()
    {
        if (_mongo.IsAvailable)
            _factory = new ApiFactory(_mongo.ConnectionString!, _mongo.CreateDatabaseName(), UseTransactions);
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        if (_factory is not null)
            await _factory.DisposeAsync();
    }

    protected void SkipWhenMongoIsUnavailable()
    {
        if (!_mongo.IsAvailable && MongoFixture.IsRequired)
            throw new InvalidOperationException($"MongoDB is required for this run ({MongoFixture.RequireVariable} or CI is set). {_mongo.SkipReason}");

        Skip.IfNot(_mongo.IsAvailable, _mongo.SkipReason);
    }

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

    protected async Task<ProductResult> CreateProductAsync(int stock, decimal price = 25m)
    {
        var admin = await LoginAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        using var client = CreateClient(admin.AccessToken);
        var categories = await client.GetFromJsonAsync<List<CategoryResult>>("/api/categories", Json);

        var response = await client.PostAsJsonAsync("/api/products", new
        {
            name = $"Checkout item {Guid.NewGuid():N}"[..30],
            sku = $"CO-{Guid.NewGuid():N}"[..20],
            categoryId = categories![0].Id,
            price,
            stockQuantity = stock
        });
        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return await ReadAsync<ProductResult>(response);
    }

    protected async Task<int> StockOfAsync(string productId)
    {
        using var client = CreateClient();
        var product = await client.GetFromJsonAsync<ProductResult>($"/api/products/{productId}", Json);
        return product!.StockQuantity;
    }

    protected static Task<HttpResponseMessage> AddToCartAsync(HttpClient client, string productId, int quantity) =>
        client.PostAsJsonAsync("/api/cart/items", new { productId, quantity });

    protected static Task<HttpResponseMessage> PlaceOrderAsync(HttpClient client, string? key)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/orders") { Content = JsonContent.Create(new { shippingAddress = Address() }) };
        if (key is not null)
            request.Headers.Add("Idempotency-Key", key);
        return client.SendAsync(request);
    }

    /// <summary>
    /// Reads the stock level straight from MongoDB, bypassing the API and its cache.
    /// </summary>
    protected async Task<int> StockInDatabaseAsync(string productId)
    {
        var document = await Factory.Collection("products").Find(IdFilter(productId)).FirstAsync();
        return document["stockQuantity"].ToInt32();
    }

    protected static FilterDefinition<BsonDocument> IdFilter(string id) =>
        ObjectId.TryParse(id, out var objectId)
            ? Builders<BsonDocument>.Filter.Or(Builders<BsonDocument>.Filter.Eq("_id", objectId), Builders<BsonDocument>.Filter.Eq("_id", id))
            : Builders<BsonDocument>.Filter.Eq("_id", id);

    protected async Task<string> AdminTokenAsync() => (await LoginAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword)).AccessToken;

    protected async Task UpdateProductAsync(ProductResult product, decimal? price = null)
    {
        using var client = CreateClient(await AdminTokenAsync());
        var response = await client.PutAsJsonAsync($"/api/products/{product.Id}", new
        {
            name = product.Name,
            sku = product.Sku,
            categoryId = product.CategoryId,
            price = price ?? product.Price
        });
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    protected async Task<HttpResponseMessage> AdjustStockAsync(string productId, int delta, string? accessToken = null)
    {
        using var client = CreateClient(accessToken ?? await AdminTokenAsync());
        return await client.PostAsJsonAsync($"/api/products/{productId}/stock-adjustments", new { delta, reason = "Stock count" });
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
