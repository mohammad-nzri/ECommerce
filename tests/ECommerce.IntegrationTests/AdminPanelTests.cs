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
}
