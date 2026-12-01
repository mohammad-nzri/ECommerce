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

        user.Contains("refreshTokens").Should().BeFalse("refresh tokens live in their own collection");
        var token = await Factory.Collection("refresh_tokens").Find(Builders<BsonDocument>.Filter.Eq("userId", user["_id"].ToString())).SingleAsync();
        token["tokenHash"].AsString.Should().Be(Sha256Hex(auth.RefreshToken));
        token.ToJson().Should().NotContain(auth.RefreshToken);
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

    [SkippableFact]
    public async Task Logging_in_while_a_refresh_runs_does_not_revive_the_rotated_token()
    {
        SkipWhenMongoIsUnavailable();
        var email = $"race-{Guid.NewGuid():N}@example.com";
        await RegisterAsync(email);
        using var client = CreateClient();

        for (var attempt = 0; attempt < 15; attempt++)
        {
            var current = await LoginAsync(email, "Passw0rd!");

            var refresh = client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = current.RefreshToken });
            var login = client.PostAsJsonAsync("/api/auth/login", new { email, password = "Passw0rd!" });
            await Task.WhenAll(refresh, login);
            (await refresh).StatusCode.Should().Be(HttpStatusCode.OK);
            (await login).StatusCode.Should().Be(HttpStatusCode.OK);

            var replay = await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = current.RefreshToken });
            replay.StatusCode.Should().Be(HttpStatusCode.Unauthorized, $"attempt {attempt}: a rotated token must stay revoked");
        }
    }

    [SkippableFact]
    public async Task Parallel_wrong_passwords_still_lock_the_account()
    {
        SkipWhenMongoIsUnavailable();
        var email = $"brute-{Guid.NewGuid():N}@example.com";
        await RegisterAsync(email);
        using var client = CreateClient();

        var attempts = await Task.WhenAll(Enumerable.Range(0, 20).Select(i =>
            client.PostAsJsonAsync("/api/auth/login", new { email, password = $"Wrong-{i}-password" })));

        attempts.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.Unauthorized);
        var stored = await StoredUserAsync(email);
        stored["lockoutEndUtc"].IsBsonNull.Should().BeFalse("20 failures are well above the limit of 5");

        var correct = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "Passw0rd!" });
        correct.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await ProblemCodeAsync(correct)).Should().Be("account_locked");
    }

    [SkippableFact]
    public async Task Locked_accounts_look_like_wrong_passwords_to_guessers()
    {
        SkipWhenMongoIsUnavailable();
        var email = $"locked-{Guid.NewGuid():N}@example.com";
        await RegisterAsync(email);
        using var client = CreateClient();
        for (var i = 0; i < 5; i++)
            await client.PostAsJsonAsync("/api/auth/login", new { email, password = "Wrong-password-1" });

        var guess = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "Wrong-password-2" });
        var unknown = await client.PostAsJsonAsync("/api/auth/login", new { email = $"nobody-{Guid.NewGuid():N}@example.com", password = "Wrong-password-2" });

        (await ProblemCodeAsync(guess)).Should().Be("invalid_credentials");
        (await ProblemCodeAsync(unknown)).Should().Be("invalid_credentials");
    }

    [SkippableFact]
    public async Task The_admin_login_form_is_rate_limited()
    {
        SkipWhenMongoIsUnavailable();
        await using var factory = new ApiFactory(Mongo.ConnectionString!, Mongo.CreateDatabaseName(),
            overrides: new Dictionary<string, string?> { ["RateLimiting:AuthPermitLimit"] = "3" });
        using var browser = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true,
            BaseAddress = new Uri("https://localhost")
        });

        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 5; i++)
        {
            var html = await browser.GetStringAsync("/admin/account/login");
            var token = AntiforgeryField().Match(html).Groups[1].Value;
            var response = await browser.PostAsync("/admin/account/login", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Email"] = ApiFactory.AdminEmail,
                ["Password"] = "Wrong-password-1",
                ["__RequestVerificationToken"] = token
            }));
            statuses.Add(response.StatusCode);
        }

        statuses.Take(3).Should().OnlyContain(s => s == HttpStatusCode.OK);
        statuses.Skip(3).Should().OnlyContain(s => s == HttpStatusCode.TooManyRequests);
    }

    [SkippableTheory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task Admin_cookie_is_secure_when_the_proxy_reports_https(bool proxyEnabled, bool expectSecure)
    {
        SkipWhenMongoIsUnavailable();
        await using var factory = new ApiFactory(Mongo.ConnectionString!, Mongo.CreateDatabaseName(),
            overrides: new Dictionary<string, string?> { ["ReverseProxy:Enabled"] = proxyEnabled ? "true" : "false" });
        using var browser = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true,
            BaseAddress = new Uri("http://localhost")
        });
        browser.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");

        var html = await browser.GetStringAsync("/admin/account/login");
        var response = await browser.PostAsync("/admin/account/login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Email"] = ApiFactory.AdminEmail,
            ["Password"] = ApiFactory.AdminPassword,
            ["__RequestVerificationToken"] = AntiforgeryField().Match(html).Groups[1].Value
        }));

        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        var cookie = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith(".ECommerce.Admin=", StringComparison.Ordinal));
        cookie.Contains("secure", StringComparison.OrdinalIgnoreCase).Should().Be(expectSecure, cookie);
    }
}
