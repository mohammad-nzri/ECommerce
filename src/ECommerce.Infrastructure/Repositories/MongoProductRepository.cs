using System.Text.RegularExpressions;
using ECommerce.Application.Interfaces.Persistence;
using ECommerce.Domain.Entities;
using ECommerce.Infrastructure.Persistence;
using ECommerce.SharedKernel.Paging;
using MongoDB.Bson;
using MongoDB.Driver;

namespace ECommerce.Infrastructure.Repositories;

public sealed class MongoProductRepository : MongoRepository<Product>, IProductRepository
{
    public MongoProductRepository(MongoContext context, MongoSessionContext sessionContext)
        : base(context, sessionContext)
    {
    }

    public Task<PagedResult<Product>> SearchAsync(ProductSearchCriteria criteria, CancellationToken cancellationToken = default)
    {
        var builder = Builders<Product>.Filter;
        var filter = builder.Empty;

        if (criteria.PublishedOnly)
            filter &= builder.Eq(p => p.Published, true);

        if (!string.IsNullOrWhiteSpace(criteria.CategoryId))
            filter &= builder.Eq(p => p.CategoryId, criteria.CategoryId);

        if (criteria.MinPrice.HasValue)
            filter &= builder.Gte(p => p.Price, criteria.MinPrice.Value);

        if (criteria.MaxPrice.HasValue)
            filter &= builder.Lte(p => p.Price, criteria.MaxPrice.Value);

        if (criteria.InStockOnly)
            filter &= builder.Gt(p => p.StockQuantity, 0);

        if (!string.IsNullOrWhiteSpace(criteria.SearchTerm))
        {
            var pattern = new BsonRegularExpression(Regex.Escape(criteria.SearchTerm.Trim()), "i");
            filter &= builder.Or(
                builder.Regex(p => p.Name, pattern),
                builder.Regex(p => p.Sku, pattern),
                builder.Regex(p => p.ShortDescription, pattern),
                builder.AnyEq(p => p.Tags, criteria.SearchTerm.Trim().ToLowerInvariant()));
        }

        var sortBuilder = Builders<Product>.Sort;
        var sort = criteria.SortBy switch
        {
            ProductSortField.Name => criteria.Descending ? sortBuilder.Descending(p => p.Name) : sortBuilder.Ascending(p => p.Name),
            ProductSortField.Price => criteria.Descending ? sortBuilder.Descending(p => p.Price) : sortBuilder.Ascending(p => p.Price),
            ProductSortField.Stock => criteria.Descending ? sortBuilder.Descending(p => p.StockQuantity) : sortBuilder.Ascending(p => p.StockQuantity),
            _ => criteria.Descending ? sortBuilder.Descending(p => p.CreatedOnUtc) : sortBuilder.Ascending(p => p.CreatedOnUtc)
        };

        return PageAsync(filter, sort, criteria.Page, criteria.PageSize, cancellationToken);
    }
}
