using System.ComponentModel.DataAnnotations;
using ECommerce.Application.DTOs.Catalog;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace ECommerce.Admin.Areas.Admin.Models;

public sealed class CategoryModel
{
    public string? Id { get; set; }

    public string Name { get; set; } = string.Empty;

    [Display(Description = "Leave empty to generate it from the name.")]
    public string? Slug { get; set; }

    public string? Description { get; set; }

    [Display(Name = "Parent category")]
    public string? ParentCategoryId { get; set; }

    [Display(Name = "Display order")]
    public int DisplayOrder { get; set; }

    public bool Published { get; set; } = true;

    [Display(Name = "Meta title")]
    public string? MetaTitle { get; set; }

    [Display(Name = "Meta description")]
    public string? MetaDescription { get; set; }

    public List<SelectListItem> AvailableParents { get; set; } = [];

    public static CategoryModel From(CategoryDto dto) => new()
    {
        Id = dto.Id,
        Name = dto.Name,
        Slug = dto.Slug,
        Description = dto.Description,
        ParentCategoryId = dto.ParentCategoryId,
        DisplayOrder = dto.DisplayOrder,
        Published = dto.Published,
        MetaTitle = dto.MetaTitle,
        MetaDescription = dto.MetaDescription
    };

    public CategoryRequest ToRequest() => new()
    {
        Name = Name,
        Slug = Slug,
        Description = Description,
        ParentCategoryId = ParentCategoryId,
        DisplayOrder = DisplayOrder,
        Published = Published,
        MetaTitle = MetaTitle,
        MetaDescription = MetaDescription
    };
}
