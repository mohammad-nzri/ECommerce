using System.Net;
using System.Net.Http.Json;
using ECommerce.IntegrationTests.Infrastructure;

namespace ECommerce.IntegrationTests;

public class CatalogTests : IntegrationTestBase
{
    public CatalogTests(MongoFixture mongo) : base(mongo)
    {
    }

    [SkippableFact]
    public async Task Lists_seeded_products_with_paging_and_sorting()
    {
        SkipWhenMongoIsUnavailable();
        using var client = CreateClient();

        var page = await client.GetFromJsonAsync<PagedResult<ProductResult>>("/api/products?pageSize=5&sortBy=price&sortDirection=asc", Json);

        page!.Items.Should().HaveCount(5);
        page.TotalCount.Should().BeGreaterThan(5);
        page.Items.Select(p => p.Price).Should().BeInAscendingOrder();
    }

    [SkippableFact]
    public async Task Invalid_query_is_a_validation_problem()
    {
        SkipWhenMongoIsUnavailable();
        using var client = CreateClient();

        var response = await client.GetAsync("/api/products?sortBy=rating&page=0");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [SkippableFact]
    public async Task Only_admins_can_create_products()
    {
        SkipWhenMongoIsUnavailable();
        using var anonymous = CreateClient();
        var categories = await anonymous.GetFromJsonAsync<List<CategoryResult>>("/api/categories", Json);
        var body = new { name = "Integration Lamp", sku = $"IT-{Guid.NewGuid():N}"[..20], categoryId = categories![0].Id, price = 19.90m, stockQuantity = 3 };

        (await anonymous.PostAsJsonAsync("/api/products", body)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var customer = await LoginAsync(ApiFactory.CustomerEmail, ApiFactory.CustomerPassword);
        using var customerClient = CreateClient(customer.AccessToken);
        (await customerClient.PostAsJsonAsync("/api/products", body)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var admin = await LoginAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        using var adminClient = CreateClient(admin.AccessToken);
        var created = await adminClient.PostAsJsonAsync("/api/products", body);
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        created.Headers.Location.Should().NotBeNull();

        var product = await anonymous.GetFromJsonAsync<ProductResult>(created.Headers.Location, Json);
        product!.Name.Should().Be("Integration Lamp");
        product.Price.Should().Be(19.90m);
    }

    [SkippableFact]
    public async Task Unknown_product_is_not_found()
    {
        SkipWhenMongoIsUnavailable();
        using var client = CreateClient();

        var response = await client.GetAsync("/api/products/000000000000000000000000");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [SkippableFact]
    public async Task Product_updates_leave_the_stock_level_alone()
    {
        SkipWhenMongoIsUnavailable();
        var product = await CreateProductAsync(stock: 12, price: 10m);
        using var admin = CreateClient(await AdminTokenAsync());

        var response = await admin.PutAsJsonAsync($"/api/products/{product.Id}", new
        {
            name = product.Name,
            sku = product.Sku,
            categoryId = product.CategoryId,
            price = 11m,
            stockQuantity = 999
        });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await StockInDatabaseAsync(product.Id)).Should().Be(12);
        (await StockOfAsync(product.Id)).Should().Be(12);
    }

    [SkippableFact]
    public async Task Stock_is_changed_through_relative_adjustments()
    {
        SkipWhenMongoIsUnavailable();
        var product = await CreateProductAsync(stock: 10);

        var added = await AdjustStockAsync(product.Id, 5);
        added.StatusCode.Should().Be(HttpStatusCode.OK, await added.Content.ReadAsStringAsync());
        (await ReadAsync<ProductResult>(added)).StockQuantity.Should().Be(15);
        (await StockOfAsync(product.Id)).Should().Be(15, "the cached product must be refreshed");

        var tooMuch = await AdjustStockAsync(product.Id, -16);
        tooMuch.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ProblemCodeAsync(tooMuch)).Should().Be("insufficient_stock");
        (await StockInDatabaseAsync(product.Id)).Should().Be(15);

        (await AdjustStockAsync(product.Id, 0)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await AdjustStockAsync("000000000000000000000000", 1)).StatusCode.Should().Be(HttpStatusCode.NotFound);

        var customer = await RegisterAsync();
        (await AdjustStockAsync(product.Id, 100, customer.AccessToken)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await StockInDatabaseAsync(product.Id)).Should().Be(15);
    }

    [SkippableFact]
    public async Task Parallel_stock_adjustments_are_all_applied()
    {
        SkipWhenMongoIsUnavailable();
        var product = await CreateProductAsync(stock: 5);
        var token = await AdminTokenAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, 20).Select(i => AdjustStockAsync(product.Id, i % 2 == 0 ? 3 : -1, token)));

        responses.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.OK);
        (await StockInDatabaseAsync(product.Id)).Should().Be(5 + 10 * 3 - 10);
    }
}
