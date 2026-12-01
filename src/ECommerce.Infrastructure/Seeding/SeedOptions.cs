namespace ECommerce.Infrastructure.Seeding;

public sealed class SeedOptions
{
    public const string SectionName = "Seed";

    /// <summary>
    /// Run migrations and seeding when the application starts.
    /// </summary>
    public bool InitializeDatabase { get; set; } = true;

    /// <summary>
    /// Create demo categories and products on an empty database, plus the demo customer when
    /// <see cref="CustomerEmail"/> is set (never in Production). Off unless configured.
    /// </summary>
    public bool SampleData { get; set; }

    public string AdminEmail { get; set; } = string.Empty;

    public string AdminPassword { get; set; } = string.Empty;

    public string AdminFullName { get; set; } = "Store Administrator";

    public string CustomerEmail { get; set; } = string.Empty;

    public string CustomerPassword { get; set; } = string.Empty;
}
