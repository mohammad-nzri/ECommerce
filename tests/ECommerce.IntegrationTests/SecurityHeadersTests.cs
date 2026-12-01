using System.Net;
using ECommerce.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ECommerce.IntegrationTests;

public sealed class SecurityHeadersTests : IntegrationTestBase
{
    public SecurityHeadersTests(MongoFixture mongo) : base(mongo)
    {
    }

    private static string Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) ? string.Join(",", values) : string.Empty;

    [SkippableFact]
    public async Task Api_responses_carry_the_security_headers()
    {
        SkipWhenMongoIsUnavailable();
        using var client = CreateClient();

        var response = await client.GetAsync("/api/categories");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        Header(response, "X-Content-Type-Options").Should().Be("nosniff");
        Header(response, "X-Frame-Options").Should().Be("DENY");
        Header(response, "Referrer-Policy").Should().Be("no-referrer");
        Header(response, "Content-Security-Policy").Should().Contain("default-src 'none'").And.Contain("frame-ancestors 'none'");
        Header(response, "Strict-Transport-Security").Should().BeEmpty("HSTS is only sent in Production");
    }

    [SkippableFact]
    public async Task Error_responses_carry_the_security_headers_too()
    {
        SkipWhenMongoIsUnavailable();
        using var client = CreateClient();

        var response = await client.GetAsync("/api/orders");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        Header(response, "X-Content-Type-Options").Should().Be("nosniff");
    }

    [SkippableFact]
    public async Task Admin_pages_get_a_policy_that_allows_their_own_assets()
    {
        SkipWhenMongoIsUnavailable();
        using var client = CreateClient();

        var response = await client.GetAsync("/admin/account/login");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var csp = Header(response, "Content-Security-Policy");
        csp.Should().Contain("default-src 'self'").And.Contain("https://cdn.jsdelivr.net").And.Contain("frame-ancestors 'none'");
        csp.Should().NotContain("script-src 'self' 'unsafe-inline'");
        Header(response, "X-Frame-Options").Should().Be("DENY");
    }

    [SkippableFact]
    public async Task Production_sends_hsts_over_https()
    {
        SkipWhenMongoIsUnavailable();
        await using var factory = new ApiFactory(Mongo.ConnectionString!, Mongo.CreateDatabaseName(),
            overrides: ApiFactory.ProductionSeed(), environment: "Production");
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://shop.example.com") });

        var response = await client.GetAsync("/api/categories");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        Header(response, "Strict-Transport-Security").Should().Contain("max-age=");
        Header(response, "X-Content-Type-Options").Should().Be("nosniff");
    }
}
