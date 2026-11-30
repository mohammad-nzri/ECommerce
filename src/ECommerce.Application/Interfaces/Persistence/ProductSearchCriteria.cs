namespace ECommerce.Application.Interfaces.Persistence;

public enum ProductSortField
{
    Name,
    Price,
    Newest,
    Stock
}

public sealed record ProductSearchCriteria
{
    public string? SearchTerm { get; init; }

    public string? CategoryId { get; init; }

    public decimal? MinPrice { get; init; }

    public decimal? MaxPrice { get; init; }

    public bool InStockOnly { get; init; }

    public bool PublishedOnly { get; init; } = true;

    public ProductSortField SortBy { get; init; } = ProductSortField.Newest;

    public bool Descending { get; init; }

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 12;
}
