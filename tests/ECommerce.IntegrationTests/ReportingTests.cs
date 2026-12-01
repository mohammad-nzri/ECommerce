using System.Net;
using System.Net.Http.Json;
using ECommerce.Application.Interfaces.Persistence;
using ECommerce.Domain.Enums;
using ECommerce.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;

namespace ECommerce.IntegrationTests;

/// <summary>
/// Dashboard and product sales figures are aggregated by MongoDB; these tests check the numbers.
/// </summary>
public sealed class ReportingTests : IntegrationTestBase
{
    public ReportingTests(MongoFixture mongo) : base(mongo)
    {
    }

    private async Task<OrderResult> OrderAsync(string productId, int quantity)
    {
        var customer = await RegisterAsync();
        using var client = CreateClient(customer.AccessToken);
        (await AddToCartAsync(client, productId, quantity)).EnsureSuccessStatusCode();
        var response = await PlaceOrderAsync(client, Guid.NewGuid().ToString());
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return await ReadAsync<OrderResult>(response);
    }

    private async Task SetStatusAsync(string orderId, string status)
    {
        using var admin = CreateClient(await AdminTokenAsync());
        (await admin.PatchAsJsonAsync($"/api/orders/{orderId}/status", new { status })).EnsureSuccessStatusCode();
    }

    [SkippableFact]
    public async Task Product_sales_count_every_order_except_cancelled_ones()
    {
        SkipWhenMongoIsUnavailable();
        var product = await CreateProductAsync(stock: 20, price: 12.5m);
        await OrderAsync(product.Id, 2);
        await OrderAsync(product.Id, 3);
        var cancelled = await OrderAsync(product.Id, 4);
        await SetStatusAsync(cancelled.Id, "Cancelled");

        await using var scope = Factory.Services.CreateAsyncScope();
        var sales = await scope.ServiceProvider.GetRequiredService<IOrderStatistics>().ProductSalesAsync(product.Id);

        sales.UnitsSold.Should().Be(5);
        sales.Revenue.Should().Be(62.5m);
    }

    [SkippableFact]
    public async Task Revenue_sums_paid_orders_since_the_given_time()
    {
        SkipWhenMongoIsUnavailable();
        var product = await CreateProductAsync(stock: 20, price: 10m);
        var paid = await OrderAsync(product.Id, 2);
        await OrderAsync(product.Id, 1); // stays Pending
        await SetStatusAsync(paid.Id, "Paid");

        await using var scope = Factory.Services.CreateAsyncScope();
        var statistics = scope.ServiceProvider.GetRequiredService<IOrderStatistics>();
        var revenue = await statistics.RevenueAsync(DateTime.UtcNow.AddDays(-1), [OrderStatus.Paid, OrderStatus.Shipped, OrderStatus.Delivered]);
        var none = await statistics.RevenueAsync(DateTime.UtcNow.AddDays(1), [OrderStatus.Paid]);

        revenue.Should().Be(paid.Total);
        none.Should().Be(0m);
    }

    [SkippableFact]
    public async Task Orders_are_indexed_by_product()
    {
        SkipWhenMongoIsUnavailable();
        using (var client = CreateClient())
            (await client.GetAsync("/health")).EnsureSuccessStatusCode();

        var indexes = await (await Factory.Collection("orders").Indexes.ListAsync()).ToListAsync();

        indexes.Should().Contain(i => i["key"].AsBsonDocument.Contains("items.productId"));
    }
}
