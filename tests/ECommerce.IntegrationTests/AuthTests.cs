using System.Net;
using System.Net.Http.Json;
using ECommerce.IntegrationTests.Infrastructure;

namespace ECommerce.IntegrationTests;

public class AuthTests : IntegrationTestBase
{
    public AuthTests(MongoFixture mongo) : base(mongo)
    {
    }

    [SkippableFact]
    public async Task Register_login_and_read_profile()
    {
        SkipWhenMongoIsUnavailable();
        var email = $"jane-{Guid.NewGuid():N}@example.com";

        var registered = await RegisterAsync(email);
        registered.User.Role.Should().Be("Customer");

        var login = await LoginAsync(email, "Passw0rd!");
        using var client = CreateClient(login.AccessToken);
        var me = await client.GetFromJsonAsync<UserResult>("/api/auth/me", Json);

        me!.Email.Should().Be(email);
    }

    [SkippableFact]
    public async Task Profile_requires_a_token()
    {
        SkipWhenMongoIsUnavailable();
        using var client = CreateClient();

        var response = await client.GetAsync("/api/auth/me");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
    }

    [SkippableFact]
    public async Task Wrong_password_is_unauthorized()
    {
        SkipWhenMongoIsUnavailable();
        using var client = CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/login", new { email = ApiFactory.CustomerEmail, password = "nope-nope" });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await ProblemCodeAsync(response)).Should().Be("invalid_credentials");
    }

    [SkippableFact]
    public async Task Weak_password_is_a_validation_problem()
    {
        SkipWhenMongoIsUnavailable();
        using var client = CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/register", new { email = "weak@example.com", password = "abc", fullName = "Weak" });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("errors");
    }

    [SkippableFact]
    public async Task Refresh_rotates_and_detects_reuse()
    {
        SkipWhenMongoIsUnavailable();
        var registered = await RegisterAsync();
        using var client = CreateClient();

        var first = await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = registered.RefreshToken });
        first.StatusCode.Should().Be(HttpStatusCode.OK);
        var rotated = await ReadAsync<AuthResult>(first);
        rotated.RefreshToken.Should().NotBe(registered.RefreshToken);

        var reuse = await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = registered.RefreshToken });
        reuse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await ProblemCodeAsync(reuse)).Should().Be("refresh_token_reused");

        var afterReuse = await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = rotated.RefreshToken });
        afterReuse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
