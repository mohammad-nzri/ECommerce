using ECommerce.Domain.Common;

namespace ECommerce.Domain.Entities;

public class Category : BaseEntity
{
    public string Name { get; set; } = string.Empty;

    public string Slug { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string? ParentCategoryId { get; set; }

    public int DisplayOrder { get; set; }

    public bool Published { get; set; } = true;

    public string? MetaTitle { get; set; }

    public string? MetaDescription { get; set; }
}
