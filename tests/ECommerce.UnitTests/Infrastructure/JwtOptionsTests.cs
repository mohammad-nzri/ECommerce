using ECommerce.Infrastructure;
using ECommerce.Infrastructure.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace ECommerce.UnitTests.Infrastructure;

public class JwtOptionsTests
{
    private static ServiceProvider Build(string environment, string? signingKey)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Jwt:SigningKey"] = signingKey })
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<IHostEnvironment>(new TestEnvironment { EnvironmentName = environment });
        new InfrastructureStartup().ConfigureServices(services, configuration);
        return services.BuildServiceProvider();
    }

    [Fact]
    public void Development_without_a_key_gets_a_random_one_for_the_process()
    {
        using var first = Build(Environments.Development, null);
        using var second = Build(Environments.Development, "");

        var key = first.GetRequiredService<IOptions<JwtOptions>>().Value.SigningKey;

        key.Length.Should().BeGreaterThanOrEqualTo(32);
        second.GetRequiredService<IOptions<JwtOptions>>().Value.SigningKey.Should().Be(key);
    }

    [Fact]
    public void A_configured_key_is_kept_in_development()
    {
        using var provider = Build(Environments.Development, new string('x', 40));

        provider.GetRequiredService<IOptions<JwtOptions>>().Value.SigningKey.Should().Be(new string('x', 40));
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void Other_environments_refuse_to_start_without_a_key(string environment)
    {
        using var provider = Build(environment, null);

        var act = () => provider.GetRequiredService<IOptions<JwtOptions>>().Value;

        act.Should().Throw<OptionsValidationException>();
    }

    private sealed class TestEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Production;

        public string ApplicationName { get; set; } = "ECommerce.Tests";

        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
