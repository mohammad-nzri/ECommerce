using System.Net;
using System.Net.Http.Json;
using ECommerce.IntegrationTests.Infrastructure;

namespace ECommerce.IntegrationTests;

public class CheckoutTests : IntegrationTestBase
{
    public CheckoutTests(MongoFixture mongo) : base(mongo)
    {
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

    [SkippableFact]
    public async Task Cart_quantities_cannot_overflow_into_negative_orders()
    {
        SkipWhenMongoIsUnavailable();
        var product = await CreateProductAsync(stock: 10, price: 10m);
        var customer = await RegisterAsync();
        using var client = CreateClient(customer.AccessToken);

        (await AddToCartAsync(client, product.Id, 1)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await AddToCartAsync(client, product.Id, int.MaxValue)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await AddToCartAsync(client, product.Id, -1)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await client.PutAsJsonAsync($"/api/cart/items/{product.Id}", new { quantity = int.MinValue }))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var cart = await client.GetStringAsync("/api/cart");
        cart.Should().Contain("\"totalQuantity\":1");

        var order = await PlaceOrderAsync(client, Guid.NewGuid().ToString());
        order.StatusCode.Should().Be(HttpStatusCode.Created);
        (await ReadAsync<OrderResult>(order)).Total.Should().BePositive();
        (await StockInDatabaseAsync(product.Id)).Should().Be(9);
    }
}
