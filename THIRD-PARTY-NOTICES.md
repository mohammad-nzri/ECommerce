# Third-party notices

ECommerce is licensed under the [MIT License](LICENSE), copyright (c) 2026 Mohammad Mahdi Nazari.

It depends on the third-party components listed below. They are not part of this repository: NuGet
packages are downloaded at restore time and the front-end assets are loaded from a CDN at runtime.
Each component is distributed under its own license, linked below. Versions are the ones pinned in
`Directory.Packages.props` and `_AdminLayout.cshtml`.

## Runtime packages (NuGet)

| Package | Version | License |
| --- | --- | --- |
| BCrypt.Net-Next | 4.0.3 | [MIT](https://github.com/BcryptNet/bcrypt.net/blob/main/licence.txt) |
| FluentValidation | 11.9.2 | [Apache-2.0](https://github.com/FluentValidation/FluentValidation/blob/main/License.txt) |
| FluentValidation.DependencyInjectionExtensions | 11.9.2 | [Apache-2.0](https://github.com/FluentValidation/FluentValidation/blob/main/License.txt) |
| Microsoft.AspNetCore.Authentication.JwtBearer | 8.0.8 | [MIT](https://github.com/dotnet/aspnetcore/blob/main/LICENSE.txt) |
| Microsoft.Extensions.Configuration.Abstractions | 8.0.0 | [MIT](https://github.com/dotnet/runtime/blob/main/LICENSE.TXT) |
| Microsoft.Extensions.DependencyInjection.Abstractions | 8.0.2 | [MIT](https://github.com/dotnet/runtime/blob/main/LICENSE.TXT) |
| Microsoft.Extensions.Logging.Abstractions | 8.0.3 | [MIT](https://github.com/dotnet/runtime/blob/main/LICENSE.TXT) |
| Microsoft.Extensions.Options | 8.0.2 | [MIT](https://github.com/dotnet/runtime/blob/main/LICENSE.TXT) |
| MongoDB.Driver | 2.30.0 | [Apache-2.0](https://github.com/mongodb/mongo-csharp-driver/blob/main/License.txt) |
| Serilog.AspNetCore (with Serilog and its sinks) | 8.0.2 | [Apache-2.0](https://github.com/serilog/serilog-aspnetcore/blob/dev/LICENSE) |
| Swashbuckle.AspNetCore | 6.7.3 | [MIT](https://github.com/domaindrivendev/Swashbuckle.AspNetCore/blob/master/LICENSE); bundles Swagger UI, [Apache-2.0](https://github.com/swagger-api/swagger-ui/blob/master/LICENSE) |
| System.IdentityModel.Tokens.Jwt | 7.7.1 | [MIT](https://github.com/AzureAD/azure-activedirectory-identitymodel-extensions-for-dotnet/blob/dev/LICENSE.txt) |

### Transitive packages pinned to patched versions

| Package | Version | License |
| --- | --- | --- |
| SharpCompress | 0.48.1 | [MIT](https://github.com/adamhathcock/sharpcompress/blob/master/LICENSE.txt) |
| Snappier | 1.3.3 | [BSD-3-Clause](https://github.com/brantburnett/Snappier/blob/main/LICENSE) |
| System.Text.Json | 8.0.6 | [MIT](https://github.com/dotnet/runtime/blob/main/LICENSE.TXT) |
| SSH.NET (tests only, via Testcontainers) | 2026.0.1 | [MIT](https://github.com/sshnet/SSH.NET/blob/develop/LICENSE) |

The .NET runtime and ASP.NET Core shared framework are [MIT](https://github.com/dotnet/runtime/blob/main/LICENSE.TXT) licensed.

## Test-only packages (NuGet)

| Package | Version | License |
| --- | --- | --- |
| coverlet.collector | 6.0.2 | [MIT](https://github.com/coverlet-coverage/coverlet/blob/master/LICENSE) |
| FluentAssertions | 6.12.1 | [Apache-2.0](https://github.com/fluentassertions/fluentassertions/blob/6.12.1/LICENSE) |
| Microsoft.AspNetCore.Mvc.Testing | 8.0.8 | [MIT](https://github.com/dotnet/aspnetcore/blob/main/LICENSE.txt) |
| Microsoft.NET.Test.Sdk | 17.11.1 | [MIT](https://github.com/microsoft/vstest/blob/main/LICENSE) |
| NSubstitute | 5.1.0 | [BSD-3-Clause](https://github.com/nsubstitute/NSubstitute/blob/main/LICENSE.txt) |
| Testcontainers.MongoDb | 3.10.0 | [MIT](https://github.com/testcontainers/testcontainers-dotnet/blob/develop/LICENSE) |
| xunit | 2.9.2 | [Apache-2.0](https://github.com/xunit/xunit/blob/main/LICENSE) |
| xunit.runner.visualstudio | 2.8.2 | [Apache-2.0](https://github.com/xunit/visualstudio.xunit/blob/main/License.txt) |
| Xunit.SkippableFact | 1.4.13 | [MS-PL](https://github.com/AArnott/Xunit.SkippableFact/blob/main/LICENSE) |

**FluentAssertions must stay on 6.x.** Version 6.12.1 is Apache-2.0. Version 8.0 and later are
released under a commercial license (free only for non-commercial use), so do not upgrade it without
checking the license; `Directory.Packages.props` pins it to 6.12.1.

## Front-end assets (loaded from cdn.jsdelivr.net)

| Asset | Version | License |
| --- | --- | --- |
| Bootstrap (CSS and JS bundle, includes Popper) | 5.3.3 | [MIT](https://github.com/twbs/bootstrap/blob/main/LICENSE) |
| Bootstrap Icons | 1.11.3 | [MIT](https://github.com/twbs/icons/blob/main/LICENSE) |

## Container images and tools

The Dockerfile builds on `mcr.microsoft.com/dotnet/sdk:8.0` and `mcr.microsoft.com/dotnet/aspnet:8.0`
([.NET Docker images license terms](https://github.com/dotnet/dotnet-docker)), and docker-compose and
CI run the official `mongo:7.0` image. MongoDB Community Server is licensed under the
[Server Side Public License (SSPL)](https://www.mongodb.com/legal/licensing/server-side-public-license);
it runs as a separate service and is not distributed with this project.
