using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ECommerce.SharedKernel.Modules;

/// <summary>
/// A unit of service registration. Every layer ships one and the host lists them, so the host
/// does not need to know what each layer registers.
/// </summary>
public interface IStartupApplication
{
    /// <summary>
    /// Lower values run first.
    /// </summary>
    int Priority { get; }

    void ConfigureServices(IServiceCollection services, IConfiguration configuration);
}
