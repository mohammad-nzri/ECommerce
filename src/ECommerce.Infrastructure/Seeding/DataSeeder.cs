using ECommerce.Application.Interfaces.Configuration;
using ECommerce.Application.Interfaces.Persistence;
using ECommerce.Application.Interfaces.Security;
using ECommerce.Domain.Entities;
using ECommerce.Domain.Enums;
using ECommerce.Domain.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ECommerce.Infrastructure.Seeding;

/// <summary>
/// Prepares an empty database: default settings, the administrator account and optional demo data.
/// Every step checks what already exists, so running it again is harmless.
/// </summary>
public sealed class DataSeeder
{
    private readonly IRepository<User> _users;
    private readonly IRepository<Category> _categories;
    private readonly IProductRepository _products;
    private readonly ISettingService _settingService;
    private readonly IRepository<Setting> _settings;
    private readonly IPasswordHasher _passwordHasher;
    private readonly SeedOptions _options;
    private readonly TimeProvider _clock;
    private readonly ILogger<DataSeeder> _logger;

    public DataSeeder(
        IRepository<User> users,
        IRepository<Category> categories,
        IProductRepository products,
        ISettingService settingService,
        IRepository<Setting> settings,
        IPasswordHasher passwordHasher,
        IOptions<SeedOptions> options,
        TimeProvider clock,
        ILogger<DataSeeder> logger)
    {
        _users = users;
        _categories = categories;
        _products = products;
        _settingService = settingService;
        _settings = settings;
        _passwordHasher = passwordHasher;
        _options = options.Value;
        _clock = clock;
        _logger = logger;
    }

    private DateTime UtcNow => _clock.GetUtcNow().UtcDateTime;

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        await EnsureSettingsAsync<StoreSettings>(cancellationToken);
        await EnsureSettingsAsync<CatalogSettings>(cancellationToken);
        await EnsureSettingsAsync<OrderSettings>(cancellationToken);
        await EnsureSettingsAsync<SecuritySettings>(cancellationToken);

        await EnsureUserAsync(_options.AdminEmail, _options.AdminPassword, _options.AdminFullName, UserRole.Admin, cancellationToken);

        if (!_options.SampleData)
            return;

        await EnsureUserAsync(_options.CustomerEmail, _options.CustomerPassword, "Demo Customer", UserRole.Customer, cancellationToken);

        if (await _categories.CountAsync(cancellationToken: cancellationToken) == 0)
            await SeedCatalogAsync(cancellationToken);
    }

    private async Task EnsureSettingsAsync<T>(CancellationToken cancellationToken) where T : class, Domain.Common.ISettings, new()
    {
        if (!await _settings.AnyAsync(s => s.Name == typeof(T).Name, cancellationToken))
            await _settingService.SaveAsync(new T(), cancellationToken);
    }

    private async Task EnsureUserAsync(string email, string password, string fullName, UserRole role, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            if (role == UserRole.Admin)
                _logger.LogWarning("Seed:AdminEmail or Seed:AdminPassword is not configured; no administrator account was created");
            return;
        }

        var normalized = User.Normalize(email);
        if (await _users.AnyAsync(u => u.NormalizedEmail == normalized, cancellationToken))
            return;

        await _users.InsertAsync(new User
        {
            Email = email.Trim(),
            NormalizedEmail = normalized,
            FullName = fullName,
            PasswordHash = _passwordHasher.Hash(password),
            Role = role,
            CreatedOnUtc = UtcNow
        }, cancellationToken);

        _logger.LogInformation("Seeded {Role} account {Email}", role, email);
    }

    private async Task SeedCatalogAsync(CancellationToken cancellationToken)
    {
        var categories = new Dictionary<string, Category>
        {
            ["electronics"] = NewCategory("Electronics", "electronics", "Keyboards, audio and everyday gadgets.", 1),
            ["books"] = NewCategory("Books", "books", "Software engineering and design books.", 2),
            ["home"] = NewCategory("Home & Kitchen", "home-kitchen", "Coffee gear and desk essentials.", 3),
            ["sports"] = NewCategory("Sports & Outdoors", "sports-outdoors", "Gear for staying active.", 4)
        };

        foreach (var category in categories.Values)
            await _categories.InsertAsync(category, cancellationToken);

        var products = new[]
        {
            NewProduct("Mechanical Keyboard K2", "EL-KB-002", categories["electronics"], 89.90m, 99.90m, 25,
                "Compact 75% layout with hot-swappable brown switches.", "keyboard", "peripherals"),
            NewProduct("Wireless Mouse M340", "EL-MS-340", categories["electronics"], 24.50m, null, 60,
                "Silent clicks and an 18-month battery life.", "mouse", "peripherals"),
            NewProduct("Noise Cancelling Headphones", "EL-HP-700", categories["electronics"], 249.00m, 279.00m, 12,
                "Over-ear headphones with adaptive noise cancelling.", "audio"),
            NewProduct("USB-C Hub 7-in-1", "EL-HB-007", categories["electronics"], 39.99m, null, 3,
                "HDMI 4K, SD card reader and 100 W pass-through charging.", "usb-c", "accessories"),
            NewProduct("Clean Architecture", "BK-CA-001", categories["books"], 34.99m, null, 40,
                "A craftsman's guide to software structure and design.", "architecture"),
            NewProduct("Designing Data-Intensive Applications", "BK-DD-001", categories["books"], 45.00m, 52.00m, 18,
                "The big ideas behind reliable, scalable and maintainable systems.", "databases", "distributed-systems"),
            NewProduct("Domain-Driven Design Distilled", "BK-DD-002", categories["books"], 27.50m, null, 0,
                "A short, practical introduction to DDD.", "ddd"),
            NewProduct("Pour-Over Coffee Set", "HK-CF-010", categories["home"], 42.00m, null, 15,
                "Glass dripper, carafe and 100 paper filters.", "coffee"),
            NewProduct("Burr Coffee Grinder", "HK-CF-020", categories["home"], 129.00m, 149.00m, 7,
                "40 grind settings from espresso to cold brew.", "coffee"),
            NewProduct("Bamboo Desk Organizer", "HK-DO-001", categories["home"], 19.90m, null, 30,
                "Keeps cables, pens and notes in one place.", "desk"),
            NewProduct("Yoga Mat Pro 6mm", "SP-YM-006", categories["sports"], 32.00m, null, 22,
                "Non-slip mat with an alignment guide.", "yoga"),
            NewProduct("Insulated Water Bottle 750ml", "SP-WB-750", categories["sports"], 21.00m, 25.00m, 2,
                "Keeps drinks cold for 24 hours.", "hydration")
        };

        foreach (var product in products)
            await _products.InsertAsync(product, cancellationToken);

        _logger.LogInformation("Seeded {CategoryCount} categories and {ProductCount} products", categories.Count, products.Length);
    }

    private Category NewCategory(string name, string slug, string description, int order) => new()
    {
        Name = name,
        Slug = slug,
        Description = description,
        DisplayOrder = order,
        Published = true,
        MetaTitle = name,
        CreatedOnUtc = UtcNow
    };

    private Product NewProduct(
        string name, string sku, Category category, decimal price, decimal? oldPrice, int stock, string description, params string[] tags)
    {
        var slug = Application.Services.SlugGenerator.Generate(name);
        return new Product
        {
            Name = name,
            Slug = slug,
            Sku = sku,
            CategoryId = category.Id,
            Price = price,
            OldPrice = oldPrice,
            StockQuantity = stock,
            ShortDescription = description,
            FullDescription = $"<p>{description}</p>",
            Published = true,
            Tags = [.. tags],
            Pictures = [new ProductPicture { Url = $"https://picsum.photos/seed/{slug}/600/600", AltText = name }],
            MetaTitle = name,
            MetaDescription = description,
            CreatedOnUtc = UtcNow
        };
    }
}
