namespace ECommerce.Application.DTOs.Catalog;

public sealed record CategoryDto
{
    /// <example>66f1c2a9e4b0a1b2c3d4e5f6</example>
    public required string Id { get; init; }

    /// <example>Books</example>
    public required string Name { get; init; }

    /// <example>books</example>
    public required string Slug { get; init; }

    public string? Description { get; init; }

    public string? ParentCategoryId { get; init; }

    public int DisplayOrder { get; init; }

    public bool Published { get; init; }

    public string? MetaTitle { get; init; }

    public string? MetaDescription { get; init; }
}

public sealed record CategoryRequest
{
    /// <example>Books</example>
    public string Name { get; init; } = string.Empty;

    /// <summary>
    /// URL-friendly name. Generated from <see cref="Name"/> when omitted.
    /// </summary>
    /// <example>books</example>
    public string? Slug { get; init; }

    /// <example>Printed and digital books</example>
    public string? Description { get; init; }

    public string? ParentCategoryId { get; init; }

    /// <example>1</example>
    public int DisplayOrder { get; init; }

    public bool Published { get; init; } = true;

    public string? MetaTitle { get; init; }

    public string? MetaDescription { get; init; }
}
