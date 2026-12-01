using System.Linq.Expressions;
using System.Reflection;
using System.Text.Json;
using ECommerce.Application.Interfaces.Persistence;
using ECommerce.Domain.Common;
using ECommerce.SharedKernel.Paging;

namespace ECommerce.UnitTests.Fakes;

/// <summary>
/// Repository backed by a dictionary. Documents are stored and returned as copies, like a real
/// database, so tests notice when a change is not saved.
/// </summary>
public class InMemoryRepository<T> : IRepository<T> where T : BaseEntity
{
    private static readonly JsonSerializerOptions JsonOptions = new() { IncludeFields = false };

    private readonly Dictionary<string, string> _documents = new();
    private readonly object _sync = new();
    private int _sequence;

    public IReadOnlyList<T> Documents
    {
        get
        {
            lock (_sync)
                return _documents.Values.Select(Deserialize).ToList();
        }
    }

    public void Seed(params T[] entities)
    {
        foreach (var entity in entities)
            InsertAsync(entity).GetAwaiter().GetResult();
    }

    public virtual Task<T?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        lock (_sync)
            return Task.FromResult(_documents.TryGetValue(id, out var json) ? Deserialize(json) : null);
    }

    public virtual Task<T?> FirstOrDefaultAsync(Expression<Func<T, bool>> filter, CancellationToken cancellationToken = default) =>
        Task.FromResult(Documents.FirstOrDefault(filter.Compile()));

    public Task<List<T>> FindAsync(Expression<Func<T, bool>> filter, CancellationToken cancellationToken = default) =>
        Task.FromResult(Documents.Where(filter.Compile()).ToList());

    public Task<List<T>> GetAllAsync(CancellationToken cancellationToken = default) => Task.FromResult(Documents.ToList());

    public Task<bool> AnyAsync(Expression<Func<T, bool>> filter, CancellationToken cancellationToken = default) =>
        Task.FromResult(Documents.Any(filter.Compile()));

    public Task<long> CountAsync(Expression<Func<T, bool>>? filter = null, CancellationToken cancellationToken = default) =>
        Task.FromResult((long)(filter is null ? Documents.Count : Documents.Count(filter.Compile())));

    public Task<PagedResult<T>> GetPagedAsync(
        Expression<Func<T, bool>> filter,
        Expression<Func<T, object>> orderBy,
        bool descending,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var matching = Documents.Where(filter.Compile());
        var ordered = descending ? matching.OrderByDescending(orderBy.Compile()) : matching.OrderBy(orderBy.Compile());
        var list = ordered.ToList();
        var items = list.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return Task.FromResult(new PagedResult<T>(items, page, pageSize, list.Count));
    }

    public virtual Task InsertAsync(T entity, CancellationToken cancellationToken = default)
    {
        lock (_sync)
        {
            if (string.IsNullOrEmpty(entity.Id))
                entity.Id = $"{typeof(T).Name.ToLowerInvariant()}-{++_sequence}";

            if (_documents.ContainsKey(entity.Id))
                throw new DuplicateKeyException($"Duplicate id {entity.Id}");

            _documents[entity.Id] = Serialize(entity);
        }

        return Task.CompletedTask;
    }

    public Task UpdateAsync(T entity, CancellationToken cancellationToken = default) => UpdateAsync(entity, _ => true, cancellationToken);

    public virtual Task<bool> UpdateAsync(T entity, Expression<Func<T, bool>> expectedState, CancellationToken cancellationToken = default)
    {
        lock (_sync)
        {
            if (!_documents.TryGetValue(entity.Id, out var json) || !expectedState.Compile()(Deserialize(json)))
                return Task.FromResult(false);

            _documents[entity.Id] = Serialize(entity);
            return Task.FromResult(true);
        }
    }

    public Task DeleteAsync(T entity, CancellationToken cancellationToken = default)
    {
        lock (_sync)
            _documents.Remove(entity.Id);
        return Task.CompletedTask;
    }

    public Task<bool> IncrementAsync(Expression<Func<T, bool>> filter, Expression<Func<T, int>> field, int amount, CancellationToken cancellationToken = default)
    {
        var property = (PropertyInfo)((MemberExpression)field.Body).Member;

        lock (_sync)
        {
            var match = _documents.Values.Select(Deserialize).FirstOrDefault(filter.Compile());
            if (match is null)
                return Task.FromResult(false);

            property.SetValue(match, (int)property.GetValue(match)! + amount);
            _documents[match.Id] = Serialize(match);
            return Task.FromResult(true);
        }
    }

    /// <summary>
    /// Applies <paramref name="mutate"/> to the stored copy under the repository lock, like a
    /// single-document atomic update. The mutation returns false to leave the document unchanged.
    /// </summary>
    protected T? Mutate(string id, Func<T, bool> mutate)
    {
        lock (_sync)
        {
            if (!_documents.TryGetValue(id, out var json))
                return null;

            var document = Deserialize(json);
            if (!mutate(document))
                return null;

            _documents[id] = Serialize(document);
            return document;
        }
    }

    private static string Serialize(T entity) => JsonSerializer.Serialize(entity, JsonOptions);

    private static T Deserialize(string json) => JsonSerializer.Deserialize<T>(json, JsonOptions)!;
}
