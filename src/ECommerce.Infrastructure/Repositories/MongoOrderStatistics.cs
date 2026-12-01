using ECommerce.Application.Interfaces.Persistence;
using ECommerce.Domain.Entities;
using ECommerce.Domain.Enums;
using ECommerce.Infrastructure.Persistence;
using MongoDB.Bson;
using MongoDB.Driver;

namespace ECommerce.Infrastructure.Repositories;

public sealed class MongoOrderStatistics : IOrderStatistics
{
    private readonly IMongoCollection<BsonDocument> _orders;

    public MongoOrderStatistics(MongoContext context)
    {
        _orders = context.GetCollection<Order>().Database.GetCollection<BsonDocument>(CollectionNames.For<Order>());
    }

    public async Task<decimal> RevenueAsync(DateTime sinceUtc, IReadOnlyCollection<OrderStatus> statuses, CancellationToken cancellationToken = default)
    {
        var pipeline = new[]
        {
            new BsonDocument("$match", new BsonDocument
            {
                { "createdOnUtc", new BsonDocument("$gte", sinceUtc) },
                { "status", new BsonDocument("$in", new BsonArray(statuses.Select(s => s.ToString()))) }
            }),
            new BsonDocument("$group", new BsonDocument
            {
                { "_id", BsonNull.Value },
                { "revenue", new BsonDocument("$sum", "$total") }
            })
        };

        var result = await _orders.Aggregate<BsonDocument>(pipeline, cancellationToken: cancellationToken).FirstOrDefaultAsync(cancellationToken);
        return result is null ? 0m : result["revenue"].ToDecimal();
    }

    public async Task<ProductSales> ProductSalesAsync(string productId, CancellationToken cancellationToken = default)
    {
        var pipeline = new[]
        {
            // The first match uses the items.productId index; the second keeps only this product's lines.
            new BsonDocument("$match", new BsonDocument
            {
                { "items.productId", productId },
                { "status", new BsonDocument("$ne", nameof(OrderStatus.Cancelled)) }
            }),
            new BsonDocument("$unwind", "$items"),
            new BsonDocument("$match", new BsonDocument("items.productId", productId)),
            new BsonDocument("$group", new BsonDocument
            {
                { "_id", BsonNull.Value },
                { "units", new BsonDocument("$sum", "$items.quantity") },
                { "revenue", new BsonDocument("$sum", new BsonDocument("$multiply", new BsonArray { "$items.unitPrice", "$items.quantity" })) }
            })
        };

        var result = await _orders.Aggregate<BsonDocument>(pipeline, cancellationToken: cancellationToken).FirstOrDefaultAsync(cancellationToken);
        return result is null
            ? new ProductSales(0, 0m)
            : new ProductSales(result["units"].ToInt64(), result["revenue"].ToDecimal());
    }
}
