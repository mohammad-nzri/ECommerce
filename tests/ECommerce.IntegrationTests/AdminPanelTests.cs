using System.Net;
using System.Text.RegularExpressions;
using ECommerce.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ECommerce.IntegrationTests;

public partial class AdminPanelTests : IntegrationTestBase
{
    public AdminPanelTests(MongoFixture mongo) : base(mongo)
    {
    }

    private HttpClient CreateBrowser() => Factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        AllowAutoRedirect = false,
        HandleCookies = true,
        BaseAddress = new Uri("https://localhost")
    });

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryField();

    private static async Task<string> AntiforgeryTokenAsync(HttpClient client, string url)
    {
        var html = await client.GetStringAsync(url);
        return AntiforgeryField().Match(html).Groups[1].Value;
    }

    private async Task<HttpResponseMessage> SignInAsync(HttpClient client, string email, string password)
    {
        var token = await AntiforgeryTokenAsync(client, "/admin/account/login");
        return await client.PostAsync("/admin/account/login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Email"] = email,
            ["Password"] = password,
            ["__RequestVerificationToken"] = token
        }));
    }

    [SkippableFact]
    public async Task Anonymous_visitors_are_sent_to_the_login_page()
    {
        SkipWhenMongoIsUnavailable();
        using var client = CreateBrowser();

        var response = await client.GetAsync("/admin");

        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        response.Headers.Location!.ToString().Should().Contain("/admin/account/login");
    }

    [SkippableFact]
    public async Task Admin_can_sign_in_and_open_the_tabbed_pages()
    {
        SkipWhenMongoIsUnavailable();
        using var client = CreateBrowser();

        var signIn = await SignInAsync(client, ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        signIn.StatusCode.Should().Be(HttpStatusCode.Redirect);

        var settings = await client.GetStringAsync("/admin/setting");
        settings.Should().Contain("selected-tab-settings");
        settings.Should().Contain("settings-general").And.Contain("settings-security");

        var dashboard = await client.GetAsync("/admin");
        dashboard.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [SkippableFact]
    public async Task Customers_cannot_sign_in_to_the_admin_panel()
    {
        SkipWhenMongoIsUnavailable();
        using var client = CreateBrowser();

        var response = await SignInAsync(client, ApiFactory.CustomerEmail, ApiFactory.CustomerPassword);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Contain("not allowed to use the admin panel");
    }

    [SkippableFact]
    public async Task Saving_a_product_in_the_admin_panel_keeps_the_live_stock()
    {
        SkipWhenMongoIsUnavailable();
        var product = await CreateProductAsync(stock: 9, price: 12m);
        using var client = CreateBrowser();
        await SignInAsync(client, ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        var editUrl = $"/admin/product/edit/{product.Id}";

        var edit = await client.GetStringAsync(editUrl);
        edit.Should().Contain("9 units").And.Contain("StockAdjustment");

        var token = AntiforgeryField().Match(edit).Groups[1].Value;
        var saved = await client.PostAsync(editUrl, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Name"] = product.Name,
            ["Sku"] = product.Sku,
            ["CategoryId"] = product.CategoryId,
            ["Price"] = "13",
            ["StockQuantity"] = "500",
            ["LowStockThreshold"] = "5",
            ["Published"] = "true",
            ["__RequestVerificationToken"] = token
        }));
        saved.StatusCode.Should().Be(HttpStatusCode.Redirect, await saved.Content.ReadAsStringAsync());
        (await StockInDatabaseAsync(product.Id)).Should().Be(9);

        token = await AntiforgeryTokenAsync(client, editUrl);
        var adjusted = await client.PostAsync($"/admin/product/adjuststock/{product.Id}", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["StockAdjustment"] = "-4",
            ["StockAdjustmentReason"] = "Damaged in storage",
            ["__RequestVerificationToken"] = token
        }));
        adjusted.StatusCode.Should().Be(HttpStatusCode.Redirect);
        (await StockInDatabaseAsync(product.Id)).Should().Be(5);

        token = await AntiforgeryTokenAsync(client, editUrl);
        await client.PostAsync($"/admin/product/adjuststock/{product.Id}", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["StockAdjustment"] = "-6",
            ["__RequestVerificationToken"] = token
        }));
        (await StockInDatabaseAsync(product.Id)).Should().Be(5);
        (await client.GetStringAsync(editUrl)).Should().Contain("cannot go below zero");
    }

    [SkippableTheory]
    [InlineData("/admin/product/list?page=2147483647")]
    [InlineData("/admin/order/list?page=2147483647")]
    public async Task Admin_lists_clamp_absurd_page_numbers(string url)
    {
        SkipWhenMongoIsUnavailable();
        using var client = CreateBrowser();
        await SignInAsync(client, ApiFactory.AdminEmail, ApiFactory.AdminPassword);

        (await client.GetAsync(url)).StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
