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
}
