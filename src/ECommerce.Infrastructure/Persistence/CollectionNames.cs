using ECommerce.Domain.Entities;
using ECommerce.Domain.Security;
using ECommerce.Infrastructure.Persistence.Migrations;

namespace ECommerce.Infrastructure.Persistence;

public static class CollectionNames
{
    private static readonly Dictionary<Type, string> Names = new()
    {
        [typeof(User)] = "users",
        [typeof(RefreshToken)] = "refresh_tokens",
        [typeof(Category)] = "categories",
        [typeof(Product)] = "products",
        [typeof(Cart)] = "carts",
        [typeof(Order)] = "orders",
        [typeof(Setting)] = "settings",
        [typeof(PermissionRecord)] = "permission_records",
        [typeof(MigrationRecord)] = "migrations"
    };

    public static string For<T>() => For(typeof(T));

    public static string For(Type type) =>
        Names.TryGetValue(type, out var name) ? name : type.Name.ToLowerInvariant() + "s";
}
