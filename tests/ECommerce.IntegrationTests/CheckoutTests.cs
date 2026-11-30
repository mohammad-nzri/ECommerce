using System.Net;
using System.Net.Http.Json;
using ECommerce.IntegrationTests.Infrastructure;

namespace ECommerce.IntegrationTests;

public class CheckoutTests : IntegrationTestBase
{
    public CheckoutTests(MongoFixture mongo) : base(mongo)
    {
    }

    private async Task<ProductResult> CreateProductAsync(int stock, decimal price = 25m)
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

    private async Task<int> StockOfAsync(string productId)
    {
        using var client = CreateClient();
        var product = await client.GetFromJsonAsync<ProductResult>($"/api/products/{productId}", Json);
        return product!.StockQuantity;
    }

    private static Task<HttpResponseMessage> AddToCartAsync(HttpClient client, string productId, int quantity) =>
        client.PostAsJsonAsync("/api/cart/items", new { productId, quantity });

    private static Task<HttpResponseMessage> PlaceOrderAsync(HttpClient client, string? key)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/orders") { Content = JsonContent.Create(new { shippingAddress = Address() }) };
        if (key is not null)
            request.Headers.Add("Idempotency-Key", key);
        return client.SendAsync(request);
    }

    [SkippableFact]
    public async Task Checkout_snapshots_prices_reserves_stock_and_replays_safely()
    {
        SkipWhenMongoIsUnavailable();
        var product = await CreateProductAsync(stock: 5, price: 40m);
        var customer = await RegisterAsync();
        using var client = CreateClient(customer.AccessToken);

        (await AddToCartAsync(client, product.Id, 2)).StatusCode.Should().Be(HttpStatusCode.OK);

        (await PlaceOrderAsync(client, key: null)).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var key = Guid.NewGuid().ToString();
        var created = await PlaceOrderAsync(client, key);
        created.StatusCode.Should().Be(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var order = await ReadAsync<OrderResult>(created);
        order.Status.Should().Be("Pending");
        order.Subtotal.Should().Be(80m);
        order.Items.Single().UnitPrice.Should().Be(40m);

        var replay = await PlaceOrderAsync(client, key);
        replay.StatusCode.Should().Be(HttpStatusCode.OK);
        replay.Headers.GetValues("Idempotent-Replayed").Should().ContainSingle("true");
        (await ReadAsync<OrderResult>(replay)).Id.Should().Be(order.Id);

        (await StockOfAsync(product.Id)).Should().Be(3);
        var cart = await client.GetStringAsync("/api/cart");
        cart.Should().Contain("\"totalQuantity\":0");
    }

    [SkippableFact]
    public async Task Only_one_customer_gets_the_last_unit()
    {
        SkipWhenMongoIsUnavailable();
        var product = await CreateProductAsync(stock: 1);

        var clients = new List<HttpClient>();
        for (var i = 0; i < 5; i++)
        {
            var customer = await RegisterAsync();
            var client = CreateClient(customer.AccessToken);
            (await AddToCartAsync(client, product.Id, 1)).StatusCode.Should().Be(HttpStatusCode.OK);
            clients.Add(client);
        }

        var responses = await Task.WhenAll(clients.Select(c => PlaceOrderAsync(c, Guid.NewGuid().ToString())));

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).Should().Be(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).Should().Be(4);
        (await StockOfAsync(product.Id)).Should().Be(0);

        clients.ForEach(c => c.Dispose());
    }

    [SkippableFact]
    public async Task Status_follows_the_state_machine_and_cancel_restocks()
    {
        SkipWhenMongoIsUnavailable();
        var product = await CreateProductAsync(stock: 4);
        var customer = await RegisterAsync();
        using var customerClient = CreateClient(customer.AccessToken);
        await AddToCartAsync(customerClient, product.Id, 3);
        var order = await ReadAsync<OrderResult>(await PlaceOrderAsync(customerClient, Guid.NewGuid().ToString()));
        (await StockOfAsync(product.Id)).Should().Be(1);

        (await customerClient.PatchAsJsonAsync($"/api/orders/{order.Id}/status", new { status = "Paid" }))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var admin = await LoginAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        using var adminClient = CreateClient(admin.AccessToken);

        var skip = await adminClient.PatchAsJsonAsync($"/api/orders/{order.Id}/status", new { status = "Delivered" });
        skip.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await ProblemCodeAsync(skip)).Should().Be("invalid_status_transition");

        var paid = await adminClient.PatchAsJsonAsync($"/api/orders/{order.Id}/status", new { status = "Paid", note = "captured" });
        paid.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ReadAsync<OrderResult>(paid)).AllowedNextStatuses.Should().BeEquivalentTo("Shipped", "Cancelled");

        var cancelled = await customerClient.PostAsJsonAsync($"/api/orders/{order.Id}/cancel", new { reason = "Changed my mind" });
        cancelled.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ReadAsync<OrderResult>(cancelled)).Status.Should().Be("Cancelled");
        (await StockOfAsync(product.Id)).Should().Be(4);

        var again = await customerClient.PostAsJsonAsync($"/api/orders/{order.Id}/cancel", new { });
        again.StatusCode.Should().BeOneOf(HttpStatusCode.Forbidden, HttpStatusCode.UnprocessableEntity);
        (await StockOfAsync(product.Id)).Should().Be(4);
    }

    [SkippableFact]
    public async Task Customers_cannot_see_other_customers_orders()
    {
        SkipWhenMongoIsUnavailable();
        var product = await CreateProductAsync(stock: 2);
        var owner = await RegisterAsync();
        using var ownerClient = CreateClient(owner.AccessToken);
        await AddToCartAsync(ownerClient, product.Id, 1);
        var order = await ReadAsync<OrderResult>(await PlaceOrderAsync(ownerClient, Guid.NewGuid().ToString()));

        var stranger = await RegisterAsync();
        using var strangerClient = CreateClient(stranger.AccessToken);

        var response = await strangerClient.GetAsync($"/api/orders/{order.Id}");
        response.StatusCode.Should().BeOneOf(HttpStatusCode.NotFound, HttpStatusCode.Forbidden);
    }
}
