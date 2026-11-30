using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using ECommerce.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using MongoDB.Bson;
using MongoDB.Driver;

namespace ECommerce.IntegrationTests;

public partial class SecurityTests : IntegrationTestBase
{
    public SecurityTests(MongoFixture mongo) : base(mongo)
    {
    }

    private async Task<BsonDocument> StoredUserAsync(string email) =>
        await Factory.Collection("users").Find(Builders<BsonDocument>.Filter.Eq("normalizedEmail", email.ToLowerInvariant())).FirstAsync();

    private static string Sha256Hex(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    [SkippableFact]
    public async Task Passwords_and_refresh_tokens_are_never_stored_in_plain_text()
    {
        SkipWhenMongoIsUnavailable();
        var email = $"vault-{Guid.NewGuid():N}@example.com";
        var auth = await RegisterAsync(email);

        var user = await StoredUserAsync(email);
        var passwordHash = user["passwordHash"].AsString;
        passwordHash.Should().MatchRegex(@"^\$2[aby]\$1[2-9]\$");
        user.ToJson().Should().NotContain("Passw0rd!").And.NotContain(auth.RefreshToken);

        var token = user["refreshTokens"].AsBsonArray.Single().AsBsonDocument;
        token["tokenHash"].AsString.Should().Be(Sha256Hex(auth.RefreshToken));
    }

    [SkippableFact]
    public async Task Parallel_refreshes_with_one_token_rotate_it_once()
    {
        SkipWhenMongoIsUnavailable();
        var auth = await RegisterAsync();
        using var client = CreateClient();

        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ =>
            client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = auth.RefreshToken })));

        responses.Count(r => r.StatusCode == HttpStatusCode.OK).Should().BeLessThanOrEqualTo(1);
        responses.Where(r => r.StatusCode != HttpStatusCode.OK).Should().OnlyContain(r => r.StatusCode == HttpStatusCode.Unauthorized);

        // Whatever won, the family is revoked because the token was presented more than once.
        foreach (var winner in responses.Where(r => r.StatusCode == HttpStatusCode.OK))
        {
            var rotated = await ReadAsync<AuthResult>(winner);
            (await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = rotated.RefreshToken }))
                .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }
    }

    [SkippableFact]
    public async Task Logout_revokes_the_refresh_token()
    {
        SkipWhenMongoIsUnavailable();
        var auth = await RegisterAsync();
        using var client = CreateClient(auth.AccessToken);

        (await client.PostAsJsonAsync("/api/auth/logout", new { refreshToken = auth.RefreshToken })).IsSuccessStatusCode.Should().BeTrue();

        (await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = auth.RefreshToken }))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [SkippableFact]
    public async Task Tampered_access_token_is_rejected()
    {
        SkipWhenMongoIsUnavailable();
        var auth = await RegisterAsync();
        var parts = auth.AccessToken.Split('.');
        var unsigned = $"{parts[0]}.{parts[1]}.";

        using var client = CreateClient(unsigned);

        (await client.GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    private HttpClient CreateBrowser() => Factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        AllowAutoRedirect = false,
        HandleCookies = true,
        BaseAddress = new Uri("https://localhost")
    });

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryField();

    public static TheoryData<string, string> AdminEndpoints => new()
    {
        { "GET", "/admin" },
        { "GET", "/admin/product" },
        { "GET", "/admin/product/create" },
        { "POST", "/admin/product/create" },
        { "GET", "/admin/category" },
        { "POST", "/admin/category/create" },
        { "GET", "/admin/order" },
        { "GET", "/admin/setting" },
        { "POST", "/admin/setting" }
    };

    [SkippableTheory]
    [MemberData(nameof(AdminEndpoints))]
    public async Task Admin_pages_require_the_admin_cookie(string method, string path)
    {
        SkipWhenMongoIsUnavailable();
        using var anonymous = CreateBrowser();

        var response = await anonymous.SendAsync(new HttpRequestMessage(new HttpMethod(method), path));

        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        response.Headers.Location!.ToString().Should().Contain("/admin/account/login");
    }

    [SkippableFact]
    public async Task Admin_pages_do_not_accept_api_bearer_tokens()
    {
        SkipWhenMongoIsUnavailable();
        using var client = CreateBrowser();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", await AdminTokenAsync());

        var response = await client.GetAsync("/admin/setting");

        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
    }

    [SkippableFact]
    public async Task Disabling_an_admin_ends_the_admin_session()
    {
        SkipWhenMongoIsUnavailable();
        using var client = CreateBrowser();
        var html = await client.GetStringAsync("/admin/account/login");
        var token = AntiforgeryField().Match(html).Groups[1].Value;
        (await client.PostAsync("/admin/account/login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Email"] = ApiFactory.AdminEmail,
            ["Password"] = ApiFactory.AdminPassword,
            ["__RequestVerificationToken"] = token
        }))).StatusCode.Should().Be(HttpStatusCode.Redirect);
        (await client.GetAsync("/admin/setting")).StatusCode.Should().Be(HttpStatusCode.OK);

        await Factory.Collection("users").UpdateOneAsync(
            Builders<BsonDocument>.Filter.Eq("normalizedEmail", ApiFactory.AdminEmail),
            Builders<BsonDocument>.Update.Set("isActive", false));

        var response = await client.GetAsync("/admin/setting");
        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        response.Headers.Location!.ToString().Should().Contain("/admin/account/login");
    }
}
