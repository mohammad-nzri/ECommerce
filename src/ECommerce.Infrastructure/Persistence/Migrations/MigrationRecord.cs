using ECommerce.Domain.Common;

namespace ECommerce.Infrastructure.Persistence.Migrations;

public sealed class MigrationRecord : BaseEntity
{
    public string Version { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;
}
