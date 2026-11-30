namespace ECommerce.Domain.Entities;

public class ProductPicture
{
    public string Url { get; set; } = string.Empty;

    public string? AltText { get; set; }

    public int DisplayOrder { get; set; }
}
