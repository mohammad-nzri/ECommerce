using System.Linq.Expressions;
using ECommerce.Application.Interfaces.Persistence;
using ECommerce.Domain.Common;
using ECommerce.Infrastructure.Persistence;
using ECommerce.SharedKernel.Paging;
using MongoDB.Bson;
using MongoDB.Driver;

namespace ECommerce.Infrastructure.Repositories;

public class MongoRepository<T> : IRepository<T> where T : BaseEntity
{
    private readonly MongoSessionContext _sessionContext;

    public MongoRepository(MongoContext context, MongoSessionContext sessionContext)
    {
        _sessionContext = sessionContext;
        Collection = context.GetCollection<T>();
    }

    protected IMongoCollection<T> Collection { get; }

    protected IClientSessionHandle? Session => _sessionContext.Session;

    public virtual Task<T?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(id))
            return Task.FromResult<T?>(null);

        return FirstOrDefaultAsync(e => e.Id == id, cancellationToken);
    }

    public virtual async Task<T?> FirstOrDefaultAsync(Expression<Func<T, bool>> filter, CancellationToken cancellationToken = default)
    {
        return await Find(filter).FirstOrDefaultAsync(cancellationToken);
    }

    public virtual Task<List<T>> FindAsync(Expression<Func<T, bool>> filter, CancellationToken cancellationToken = default)
    {
        return Find(filter).ToListAsync(cancellationToken);
    }

    public virtual Task<List<T>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return Find(FilterDefinition<T>.Empty).ToListAsync(cancellationToken);
    }

    public virtual async Task<bool> AnyAsync(Expression<Func<T, bool>> filter, CancellationToken cancellationToken = default)
    {
        return await Find(filter).Limit(1).CountDocumentsAsync(cancellationToken) > 0;
    }

    public virtual Task<long> CountAsync(Expression<Func<T, bool>>? filter = null, CancellationToken cancellationToken = default)
    {
        FilterDefinition<T> definition = filter is null ? FilterDefinition<T>.Empty : filter;
        return Session is null
            ? Collection.CountDocumentsAsync(definition, cancellationToken: cancellationToken)
            : Collection.CountDocumentsAsync(Session, definition, cancellationToken: cancellationToken);
    }

    public virtual async Task<PagedResult<T>> GetPagedAsync(
        Expression<Func<T, bool>> filter,
        Expression<Func<T, object>> orderBy,
        bool descending,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var sort = descending ? Builders<T>.Sort.Descending(orderBy) : Builders<T>.Sort.Ascending(orderBy);
        return await PageAsync(filter, sort, page, pageSize, cancellationToken);
    }

    public virtual async Task InsertAsync(T entity, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(entity.Id))
            entity.Id = ObjectId.GenerateNewId().ToString();

        await Translate(() => Session is null
            ? Collection.InsertOneAsync(entity, cancellationToken: cancellationToken)
            : Collection.InsertOneAsync(Session, entity, cancellationToken: cancellationToken));
    }

    public virtual Task UpdateAsync(T entity, CancellationToken cancellationToken = default)
    {
        return UpdateAsync(entity, _ => true, cancellationToken);
    }

    public virtual async Task<bool> UpdateAsync(T entity, Expression<Func<T, bool>> expectedState, CancellationToken cancellationToken = default)
    {
        var filter = Builders<T>.Filter.Eq(e => e.Id, entity.Id) & Builders<T>.Filter.Where(expectedState);

        var result = await Translate(() => Session is null
            ? Collection.ReplaceOneAsync(filter, entity, cancellationToken: cancellationToken)
            : Collection.ReplaceOneAsync(Session, filter, entity, cancellationToken: cancellationToken));

        return result.MatchedCount > 0;
    }

    public virtual Task DeleteAsync(T entity, CancellationToken cancellationToken = default)
    {
        var filter = Builders<T>.Filter.Eq(e => e.Id, entity.Id);
        return Session is null
            ? Collection.DeleteOneAsync(filter, cancellationToken)
            : Collection.DeleteOneAsync(Session, filter, cancellationToken: cancellationToken);
    }

    public virtual async Task<bool> IncrementAsync(
        Expression<Func<T, bool>> filter,
        Expression<Func<T, int>> field,
        int amount,
        CancellationToken cancellationToken = default)
    {
        var update = Builders<T>.Update.Inc(field, amount);

        var result = Session is null
            ? await Collection.UpdateOneAsync(filter, update, cancellationToken: cancellationToken)
            : await Collection.UpdateOneAsync(Session, filter, update, cancellationToken: cancellationToken);

        return result.MatchedCount > 0;
    }

    protected async Task<UpdateResult> UpdateOneAsync(FilterDefinition<T> filter, UpdateDefinition<T> update, CancellationToken cancellationToken) =>
        await Translate(() => Session is null
            ? Collection.UpdateOneAsync(filter, update, cancellationToken: cancellationToken)
            : Collection.UpdateOneAsync(Session, filter, update, cancellationToken: cancellationToken));

    protected IFindFluent<T, T> Find(FilterDefinition<T> filter) =>
        Session is null ? Collection.Find(filter) : Collection.Find(Session, filter);

    protected async Task<PagedResult<T>> PageAsync(
        FilterDefinition<T> filter,
        SortDefinition<T> sort,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        page = Math.Clamp(page, 1, PagingLimits.MaxPage);
        pageSize = Math.Max(pageSize, 1);
        var skip = (long)(page - 1) * pageSize;
        if (skip > int.MaxValue)
            return PagedResult<T>.Empty(page, pageSize);

        var total = await Find(filter).CountDocumentsAsync(cancellationToken);
        if (total == 0)
            return PagedResult<T>.Empty(page, pageSize);

        // The id is a tie-breaker so documents with equal sort keys keep a stable order across pages.
        var items = await Find(filter)
            .Sort(Builders<T>.Sort.Combine(sort, Builders<T>.Sort.Ascending(e => e.Id)))
            .Skip((int)skip)
            .Limit(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<T>(items, page, pageSize, total);
    }

    protected static async Task<TResult> Translate<TResult>(Func<Task<TResult>> write)
    {
        try
        {
            return await write();
        }
        catch (MongoWriteException ex) when (ex.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            throw new DuplicateKeyException(ex.WriteError.Message, ex, IndexNameOf(ex.WriteError.Message));
        }
    }

    /// <summary>
    /// Reads the index name from a duplicate key message
    /// ("E11000 duplicate key error collection: db.orders index: orderNumber_1 dup key: ...").
    /// </summary>
    internal static string? IndexNameOf(string? message)
    {
        if (message is null)
            return null;

        var match = System.Text.RegularExpressions.Regex.Match(message, @"index: (\S+) dup key");
        return match.Success ? match.Groups[1].Value : null;
    }

    protected static async Task Translate(Func<Task> write)
    {
        await Translate(async () =>
        {
            await write();
            return true;
        });
    }
}
