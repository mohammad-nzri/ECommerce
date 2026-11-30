namespace ECommerce.Infrastructure.Seeding;

public sealed class SeedOptions
{
    public const string SectionName = "Seed";

    /// <summary>
    /// Run migrations and seeding when the application starts.
    /// </summary>
    public bool InitializeDatabase { get; set; } = true;

    /// <summary>
    /// Create demo categories, products and a demo customer on an empty database.
    /// </summary>
    public bool SampleData { get; set; } = true;

    public string AdminEmail { get; set; } = string.Empty;

    public string AdminPassword { get; set; } = string.Empty;

    public string AdminFullName { get; set; } = "Store Administrator";

    public string CustomerEmail { get; set; } = string.Empty;

    public string CustomerPassword { get; set; } = string.Empty;
}
