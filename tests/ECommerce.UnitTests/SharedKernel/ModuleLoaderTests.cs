using ECommerce.SharedKernel.Modules;
using ECommerce.Web.Common.Modules;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ECommerce.UnitTests.SharedKernel;

public class ModuleLoaderTests
{
    private sealed class Late : IStartupApplication
    {
        public int Priority => 1000;

        public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
        {
        }
    }

    private sealed class Early : IStartupApplication
    {
        public int Priority => 0;

        public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
        {
        }
    }

    [Fact]
    public void Modules_run_in_priority_order_whatever_order_they_are_listed_in() =>
        ModuleLoader.Order([new Late(), new Early()]).Select(m => m.GetType()).Should().Equal(typeof(Early), typeof(Late));

    [Fact]
    public void A_module_listed_twice_is_refused()
    {
        var act = () => ModuleLoader.Order([new Early(), new Early()]);

        act.Should().Throw<InvalidOperationException>();
    }
}
