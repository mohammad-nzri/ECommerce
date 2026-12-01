using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using ECommerce.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using MongoDB.Bson;
using MongoDB.Driver;

namespace ECommerce.IntegrationTests;

/// <summary>
/// Ownership, CSRF and account-state checks that each guard a single line of code.
/// </summary>
public partial class AccessControlTests : IntegrationTestBase
{
    public AccessControlTests(MongoFixture mongo) : base(mongo)
    {
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryField();

    private async Task<(HttpClient Client, OrderResult Order)> CustomerWithOrderAsync()
    {
        var product = await CreateProductAsync(stock: 10);
        var customer = await RegisterAsync();
        var client = CreateClient(customer.AccessToken);
        (await AddToCartAsync(client, product.Id, 1)).StatusCode.Should().Be(HttpStatusCode.OK);
        var order = await ReadAsync<OrderResult>(await PlaceOrderAsync(client, Guid.NewGuid().ToString()));
        return (client, order);
    }

    [SkippableFact]
    public async Task Customers_cannot_cancel_someone_elses_order()
    {
        SkipWhenMongoIsUnavailable();
        var (owner, order) = await CustomerWithOrderAsync();
        using var _ = owner;
        using var other = CreateClient((await RegisterAsync()).AccessToken);

        var response = await other.PostAsJsonAsync($"/api/orders/{order.Id}/cancel", new { reason = "not mine" });

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var stored = await Factory.Collection("orders").Find(IdFilter(order.Id)).FirstAsync();
        stored["status"].AsString.Should().Be("Pending");
    }

    [SkippableFact]
    public async Task Customers_cannot_list_someone_elses_orders()
    {
        SkipWhenMongoIsUnavailable();
        var (owner, order) = await CustomerWithOrderAsync();
        using var _ = owner;
        var ownerId = (await owner.GetFromJsonAsync<UserResult>("/api/auth/me", Json))!.Id;
        using var other = CreateClient((await RegisterAsync()).AccessToken);

        var page = await other.GetFromJsonAsync<PagedResult<OrderResult>>($"/api/orders?userId={ownerId}", Json);
        page!.Items.Should().BeEmpty();
        page.TotalCount.Should().Be(0);

        var own = await owner.GetFromJsonAsync<PagedResult<OrderResult>>("/api/orders", Json);
        own!.Items.Should().ContainSingle(o => o.Id == order.Id);
    }

    [SkippableFact]
    public async Task Admin_form_posts_without_an_antiforgery_token_are_rejected()
    {
        SkipWhenMongoIsUnavailable();
        var product = await CreateProductAsync(stock: 3);
        using var browser = Factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true,
            BaseAddress = new Uri("https://localhost")
        });
        var html = await browser.GetStringAsync("/admin/account/login");
        (await browser.PostAsync("/admin/account/login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Email"] = ApiFactory.AdminEmail,
            ["Password"] = ApiFactory.AdminPassword,
            ["__RequestVerificationToken"] = AntiforgeryField().Match(html).Groups[1].Value
        }))).StatusCode.Should().Be(HttpStatusCode.Redirect);

        var response = await browser.PostAsync($"/admin/product/delete/{product.Id}", new FormUrlEncodedContent(new Dictionary<string, string>()));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Factory.Collection("products").CountDocumentsAsync(IdFilter(product.Id))).Should().Be(1);
    }

    [SkippableFact]
    public async Task Disabled_accounts_cannot_refresh_their_tokens()
    {
        SkipWhenMongoIsUnavailable();
        var email = $"disabled-{Guid.NewGuid():N}@example.com";
        var auth = await RegisterAsync(email);
        await Factory.Collection("users").UpdateOneAsync(
            Builders<BsonDocument>.Filter.Eq("normalizedEmail", email),
            Builders<BsonDocument>.Update.Set("isActive", false));
        using var client = CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = auth.RefreshToken });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await ProblemCodeAsync(response)).Should().Be("account_disabled");
    }

    [SkippableTheory]
    [InlineData("/api/products?page=2147483647")]
    [InlineData("/api/products?page=10001")]
    [InlineData("/api/orders?page=2147483647")]
    public async Task Absurd_page_numbers_are_rejected(string url)
    {
        SkipWhenMongoIsUnavailable();
        using var client = CreateClient((await RegisterAsync()).AccessToken);

        var response = await client.GetAsync(url);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [SkippableFact]
    public async Task The_last_allowed_page_is_simply_empty()
    {
        SkipWhenMongoIsUnavailable();
        using var client = CreateClient();

        var page = await client.GetFromJsonAsync<PagedResult<ProductResult>>("/api/products?page=10000&pageSize=1000", Json);

        page!.Items.Should().BeEmpty();
    }
}
