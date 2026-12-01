using System.Net;
using System.Net.Http.Json;
using ECommerce.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;

namespace ECommerce.IntegrationTests;

/// <summary>
/// Stock, idempotency and partial-failure behaviour of checkout. The same tests run twice: once with
/// multi-document transactions and once against the compensation path used on standalone servers.
/// </summary>
public abstract class ConsistencyTests : IntegrationTestBase
{
    protected ConsistencyTests(MongoFixture mongo) : base(mongo)
    {
    }

    private async Task<List<HttpClient>> CustomersWithCartAsync(int count, string productId, Func<int, int> quantity)
    {
        var clients = new List<HttpClient>();
        for (var i = 0; i < count; i++)
        {
            var customer = await RegisterAsync();
            var client = CreateClient(customer.AccessToken);
            (await AddToCartAsync(client, productId, quantity(i))).StatusCode.Should().Be(HttpStatusCode.OK);
            clients.Add(client);
        }

        return clients;
    }

    private Task<long> OrderCountAsync(FilterDefinition<BsonDocument>? filter = null) =>
        Factory.Collection("orders").CountDocumentsAsync(filter ?? Builders<BsonDocument>.Filter.Empty);

    [SkippableFact]
    public async Task A_duplicate_key_names_the_index_that_was_violated()
    {
        SkipWhenMongoIsUnavailable();
        using (var client = CreateClient()) // starting the app runs the migrations that create the indexes
            (await client.GetAsync("/health")).EnsureSuccessStatusCode();
        await using var scope = Factory.Services.CreateAsyncScope();
        var orders = scope.ServiceProvider.GetRequiredService<ECommerce.Application.Interfaces.Persistence.IRepository<ECommerce.Domain.Entities.Order>>();

        await orders.InsertAsync(new ECommerce.Domain.Entities.Order { OrderNumber = "ORD-DUP-1", UserId = "u1", IdempotencyKey = "k1" });
        var act = () => orders.InsertAsync(new ECommerce.Domain.Entities.Order { OrderNumber = "ORD-DUP-1", UserId = "u2", IdempotencyKey = "k2" });

        (await act.Should().ThrowAsync<ECommerce.Application.Interfaces.Persistence.DuplicateKeyException>())
            .Which.IndexName.Should().Be("orderNumber_1");
    }

    [SkippableFact]
    public async Task Parallel_adds_to_a_new_cart_keep_every_line()
    {
        SkipWhenMongoIsUnavailable();
        var products = new List<ProductResult>();
        for (var i = 0; i < 6; i++)
            products.Add(await CreateProductAsync(stock: 10));
        var customer = await RegisterAsync();
        using var client = CreateClient(customer.AccessToken);

        var responses = await Task.WhenAll(products.Select(p => AddToCartAsync(client, p.Id, 1)));

        responses.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.OK);
        var cart = await client.GetFromJsonAsync<System.Text.Json.JsonElement>("/api/cart");
        cart.GetProperty("items").GetArrayLength().Should().Be(products.Count);
    }

    [SkippableFact]
    public async Task Parallel_orders_for_the_last_unit_sell_it_exactly_once()
    {
        SkipWhenMongoIsUnavailable();
        var product = await CreateProductAsync(stock: 1);
        var clients = await CustomersWithCartAsync(8, product.Id, _ => 1);

        var responses = await Task.WhenAll(clients.Select(c => PlaceOrderAsync(c, Guid.NewGuid().ToString())));

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).Should().Be(1);
        responses.Where(r => r.StatusCode != HttpStatusCode.Created).Should().OnlyContain(r => r.StatusCode == HttpStatusCode.Conflict);
        (await StockInDatabaseAsync(product.Id)).Should().Be(0);
        (await OrderCountAsync()).Should().Be(1);
        clients.ForEach(c => c.Dispose());
    }

    [SkippableFact]
    public async Task Parallel_orders_never_take_more_than_the_stock()
    {
        SkipWhenMongoIsUnavailable();
        const int initialStock = 7;
        var product = await CreateProductAsync(stock: initialStock);
        var quantities = new[] { 3, 2, 2, 1, 3, 2, 1, 3, 2, 1 };
        var clients = await CustomersWithCartAsync(quantities.Length, product.Id, i => Math.Min(quantities[i], initialStock));

        var responses = await Task.WhenAll(clients.Select(c => PlaceOrderAsync(c, Guid.NewGuid().ToString())));

        var sold = responses.Select((r, i) => r.StatusCode == HttpStatusCode.Created ? quantities[i] : 0).Sum();
        var stock = await StockInDatabaseAsync(product.Id);
        stock.Should().BeGreaterThanOrEqualTo(0);
        (initialStock - stock).Should().Be(sold);
        responses.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.Created || r.StatusCode == HttpStatusCode.Conflict);
        (await OrderCountAsync()).Should().Be(responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        clients.ForEach(c => c.Dispose());
    }

    [SkippableFact]
    public async Task Parallel_requests_with_the_same_key_create_one_order()
    {
        SkipWhenMongoIsUnavailable();
        var product = await CreateProductAsync(stock: 10);
        var customer = await RegisterAsync();
        using var client = CreateClient(customer.AccessToken);
        await AddToCartAsync(client, product.Id, 2);
        var key = Guid.NewGuid().ToString();

        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => PlaceOrderAsync(client, key)));

        var bodies = await Task.WhenAll(responses.Select(async r => (r.StatusCode, Body: await r.Content.ReadAsStringAsync())));
        bodies.Should().OnlyContain(b => b.StatusCode == HttpStatusCode.Created || b.StatusCode == HttpStatusCode.OK,
            string.Join(Environment.NewLine, bodies.Select(b => $"{(int)b.StatusCode} {b.Body}")));
        responses.Count(r => r.StatusCode == HttpStatusCode.Created).Should().Be(1);
        responses.Where(r => r.StatusCode == HttpStatusCode.OK)
            .Should().OnlyContain(r => r.Headers.GetValues("Idempotent-Replayed").Single() == "true");

        var ids = new HashSet<string>();
        foreach (var response in responses)
            ids.Add((await ReadAsync<OrderResult>(response)).Id);
        ids.Should().ContainSingle();

        (await OrderCountAsync(Builders<BsonDocument>.Filter.Eq("idempotencyKey", key))).Should().Be(1);
        (await StockInDatabaseAsync(product.Id)).Should().Be(8);
    }

    [SkippableFact]
    public async Task Failure_on_a_later_line_leaves_stock_orders_and_cart_untouched()
    {
        SkipWhenMongoIsUnavailable();
        var plenty = await CreateProductAsync(stock: 10);
        var scarce = await CreateProductAsync(stock: 5);
        var customer = await RegisterAsync();
        using var client = CreateClient(customer.AccessToken);
        await AddToCartAsync(client, plenty.Id, 3);
        await AddToCartAsync(client, scarce.Id, 4);

        // Stock drops after the cart was filled, so the second line fails after the first was reserved.
        (await AdjustStockAsync(scarce.Id, -3)).StatusCode.Should().Be(HttpStatusCode.OK);

        var response = await PlaceOrderAsync(client, Guid.NewGuid().ToString());

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ProblemCodeAsync(response)).Should().Be("insufficient_stock");
        (await StockInDatabaseAsync(plenty.Id)).Should().Be(10);
        (await StockInDatabaseAsync(scarce.Id)).Should().Be(2);
        (await OrderCountAsync()).Should().Be(0);
        (await StockOfAsync(plenty.Id)).Should().Be(10, "the API must not serve a stale cached stock level");

        var cart = await client.GetStringAsync("/api/cart");
        cart.Should().Contain("\"totalQuantity\":7");
    }

    [SkippableFact]
    public async Task Product_edits_during_checkout_never_overwrite_reserved_stock()
    {
        SkipWhenMongoIsUnavailable();
        const int initialStock = 40;
        const int orders = 30;
        var product = await CreateProductAsync(stock: initialStock, price: 20m);
        var clients = await CustomersWithCartAsync(orders, product.Id, _ => 1);
        using var admin = CreateClient(await AdminTokenAsync());

        // Every edit carries the stock level the admin saw before the orders came in.
        var edits = Enumerable.Range(0, 15).Select(async i =>
        {
            var response = await admin.PutAsJsonAsync($"/api/products/{product.Id}", new
            {
                name = product.Name,
                sku = product.Sku,
                categoryId = product.CategoryId,
                price = 20m + i,
                stockQuantity = initialStock
            });
            response.StatusCode.Should().Be(HttpStatusCode.OK);
        });
        var placing = clients.Select(c => PlaceOrderAsync(c, Guid.NewGuid().ToString())).ToList();

        await Task.WhenAll(edits);
        var responses = await Task.WhenAll(placing);

        responses.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.Created);
        (await StockInDatabaseAsync(product.Id)).Should().Be(initialStock - orders);
        (await OrderCountAsync()).Should().Be(orders);
        clients.ForEach(c => c.Dispose());
    }

    [SkippableFact]
    public async Task Concurrent_cancellations_restock_once()
    {
        SkipWhenMongoIsUnavailable();
        var product = await CreateProductAsync(stock: 5);
        var customer = await RegisterAsync();
        using var client = CreateClient(customer.AccessToken);
        await AddToCartAsync(client, product.Id, 2);
        var order = await ReadAsync<OrderResult>(await PlaceOrderAsync(client, Guid.NewGuid().ToString()));
        (await StockInDatabaseAsync(product.Id)).Should().Be(3);

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ =>
            client.PostAsync($"/api/orders/{order.Id}/cancel", System.Net.Http.Json.JsonContent.Create(new { }))));

        responses.Count(r => r.StatusCode == HttpStatusCode.OK).Should().Be(1);
        (await StockInDatabaseAsync(product.Id)).Should().Be(5);
    }
}

public sealed class ConsistencyWithTransactionsTests : ConsistencyTests
{
    public ConsistencyWithTransactionsTests(MongoFixture mongo) : base(mongo)
    {
    }

    [SkippableFact]
    public async Task Server_supports_transactions()
    {
        SkipWhenMongoIsUnavailable();
        var hello = await Factory.Database.RunCommandAsync<BsonDocument>(new BsonDocument("hello", 1));
        const string reason = "The test server is not a replica set, so transactions are not exercised.";
        if (MongoFixture.IsRequired)
            hello.Contains("setName").Should().BeTrue(reason);
        else
            Skip.IfNot(hello.Contains("setName"), reason);
    }
}

public sealed class ConsistencyWithoutTransactionsTests : ConsistencyTests
{
    public ConsistencyWithoutTransactionsTests(MongoFixture mongo) : base(mongo)
    {
    }

    protected override bool UseTransactions => false;
}
