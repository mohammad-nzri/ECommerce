using ECommerce.SharedKernel.Modules;
using Microsoft.AspNetCore.Builder;

namespace ECommerce.Web.Common.Modules;

/// <summary>
/// A startup module that also contributes middleware or endpoints to the HTTP pipeline.
/// </summary>
public interface IStartupPipeline : IStartupApplication
{
    void Configure(WebApplication app);
}
