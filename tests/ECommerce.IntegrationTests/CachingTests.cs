using System.Net.Http.Json;
using ECommerce.Application.Interfaces.Caching;
using ECommerce.Application.Interfaces.Configuration;
using ECommerce.Domain.Settings;
using ECommerce.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace ECommerce.IntegrationTests;

/// <summary>
/// Reads go through the cache; every write path must make the next read see the new data.
/// </summary>
public class CachingTests : IntegrationTestBase
{
    public CachingTests(MongoFixture mongo) : base(mongo)
    {
    }

    private async Task<ProductResult> GetProductAsync(string id)
    {
        using var client = CreateClient();
        return (await client.GetFromJsonAsync<ProductResult>($"/api/products/{id}", Json))!;
    }

    private bool IsProductCached(string id) =>
        Factory.Services.GetRequiredService<ICacheBase>().TryGet<object>(CacheKeys.ForProduct(id), out _);

    [SkippableFact]
    public async Task Product_details_are_cached_and_refreshed_after_an_update()
    {
        SkipWhenMongoIsUnavailable();
        var product = await CreateProductAsync(stock: 4, price: 10m);

        await GetProductAsync(product.Id);
        IsProductCached(product.Id).Should().BeTrue();

        await UpdateProductAsync(product, price: 12.5m);

        IsProductCached(product.Id).Should().BeFalse();
        (await GetProductAsync(product.Id)).Price.Should().Be(12.5m);
    }

    [SkippableFact]
    public async Task Stock_shown_by_the_api_follows_orders_and_cancellations()
    {
        SkipWhenMongoIsUnavailable();
        var product = await CreateProductAsync(stock: 6);
        (await GetProductAsync(product.Id)).StockQuantity.Should().Be(6);

        var customer = await RegisterAsync();
        using var client = CreateClient(customer.AccessToken);
        await AddToCartAsync(client, product.Id, 4);
        var order = await ReadAsync<OrderResult>(await PlaceOrderAsync(client, Guid.NewGuid().ToString()));

        (await GetProductAsync(product.Id)).StockQuantity.Should().Be(2);

        await client.PostAsJsonAsync($"/api/orders/{order.Id}/cancel", new { });

        (await GetProductAsync(product.Id)).StockQuantity.Should().Be(6);
    }

    [SkippableFact]
    public async Task Deleted_products_are_not_served_from_the_cache()
    {
        SkipWhenMongoIsUnavailable();
        var product = await CreateProductAsync(stock: 1);
        await GetProductAsync(product.Id);

        using var admin = CreateClient(await AdminTokenAsync());
        (await admin.DeleteAsync($"/api/products/{product.Id}")).IsSuccessStatusCode.Should().BeTrue();

        using var client = CreateClient();
        (await client.GetAsync($"/api/products/{product.Id}")).StatusCode.Should().Be(System.Net.HttpStatusCode.NotFound);
    }

    [SkippableFact]
    public async Task Category_rename_reaches_the_category_list()
    {
        SkipWhenMongoIsUnavailable();
        using var anonymous = CreateClient();
        var category = (await anonymous.GetFromJsonAsync<List<CategoryResult>>("/api/categories", Json))![0];

        using var admin = CreateClient(await AdminTokenAsync());
        (await admin.PutAsJsonAsync($"/api/categories/{category.Id}", new { name = "Renamed Category", published = true }))
            .IsSuccessStatusCode.Should().BeTrue();

        var categories = await anonymous.GetFromJsonAsync<List<CategoryResult>>("/api/categories", Json);
        categories!.Should().Contain(c => c.Id == category.Id && c.Name == "Renamed Category");
    }

    [SkippableFact]
    public async Task Saved_settings_apply_on_the_next_request()
    {
        SkipWhenMongoIsUnavailable();
        var customer = await RegisterAsync();
        using var client = CreateClient(customer.AccessToken);
        (await client.GetStringAsync("/api/cart")).Should().Contain("\"currency\":\"USD\"");

        using (var scope = Factory.Services.CreateScope())
        {
            var settings = scope.ServiceProvider.GetRequiredService<ISettingService>();
            var store = await settings.LoadAsync<StoreSettings>();
            store.Currency = "EUR";
            await settings.SaveAsync(store);
        }

        (await client.GetStringAsync("/api/cart")).Should().Contain("\"currency\":\"EUR\"");
    }

    [SkippableFact]
    public async Task Changing_a_loaded_settings_object_does_not_change_the_cached_copy()
    {
        SkipWhenMongoIsUnavailable();
        using var scope = Factory.Services.CreateScope();
        var settings = scope.ServiceProvider.GetRequiredService<ISettingService>();

        var first = await settings.LoadAsync<OrderSettings>();
        first.ShippingFlatRate = 999m;

        (await settings.LoadAsync<OrderSettings>()).ShippingFlatRate.Should().NotBe(999m);
    }
}
