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

    public async Task<bool> UpdateDetailsAsync(Product product, CancellationToken cancellationToken = default)
    {
        var update = Builders<Product>.Update
            .Set(p => p.Name, product.Name)
            .Set(p => p.Slug, product.Slug)
            .Set(p => p.Sku, product.Sku)
            .Set(p => p.ShortDescription, product.ShortDescription)
            .Set(p => p.FullDescription, product.FullDescription)
            .Set(p => p.CategoryId, product.CategoryId)
            .Set(p => p.Price, product.Price)
            .Set(p => p.OldPrice, product.OldPrice)
            .Set(p => p.LowStockThreshold, product.LowStockThreshold)
            .Set(p => p.Published, product.Published)
            .Set(p => p.Pictures, product.Pictures)
            .Set(p => p.Tags, product.Tags)
            .Set(p => p.MetaTitle, product.MetaTitle)
            .Set(p => p.MetaDescription, product.MetaDescription)
            .Set(p => p.MetaKeywords, product.MetaKeywords)
            .Set(p => p.UpdatedOnUtc, product.UpdatedOnUtc);

        var filter = Builders<Product>.Filter.Eq(p => p.Id, product.Id);
        var result = await Translate(() => Session is null
            ? Collection.UpdateOneAsync(filter, update, cancellationToken: cancellationToken)
            : Collection.UpdateOneAsync(Session, filter, update, cancellationToken: cancellationToken));

        return result.MatchedCount > 0;
    }

    public async Task<Product?> AdjustStockAsync(string productId, int delta, CancellationToken cancellationToken = default)
    {
        var builder = Builders<Product>.Filter;
        var filter = builder.Eq(p => p.Id, productId);
        if (delta < 0)
            filter &= builder.Gte(p => p.StockQuantity, -delta);

        var update = Builders<Product>.Update.Inc(p => p.StockQuantity, delta);
        var options = new FindOneAndUpdateOptions<Product> { ReturnDocument = ReturnDocument.After };

        return Session is null
            ? await Collection.FindOneAndUpdateAsync(filter, update, options, cancellationToken)
            : await Collection.FindOneAndUpdateAsync(Session, filter, update, options, cancellationToken);
    }
}
