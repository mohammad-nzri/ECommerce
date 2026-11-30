using System.Linq.Expressions;
using ECommerce.Domain.Common;
using ECommerce.SharedKernel.Paging;

namespace ECommerce.Application.Interfaces.Persistence;

/// <summary>
/// Generic data access for a single collection. Every call joins the ambient transaction
/// opened by <see cref="IUnitOfWork"/> when there is one.
/// </summary>
public interface IRepository<T> where T : BaseEntity
{
    Task<T?> GetByIdAsync(string id, CancellationToken cancellationToken = default);

    Task<T?> FirstOrDefaultAsync(Expression<Func<T, bool>> filter, CancellationToken cancellationToken = default);

    Task<List<T>> FindAsync(Expression<Func<T, bool>> filter, CancellationToken cancellationToken = default);

    Task<List<T>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<bool> AnyAsync(Expression<Func<T, bool>> filter, CancellationToken cancellationToken = default);

    Task<long> CountAsync(Expression<Func<T, bool>>? filter = null, CancellationToken cancellationToken = default);

    Task<PagedResult<T>> GetPagedAsync(
        Expression<Func<T, bool>> filter,
        Expression<Func<T, object>> orderBy,
        bool descending,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task InsertAsync(T entity, CancellationToken cancellationToken = default);

    Task UpdateAsync(T entity, CancellationToken cancellationToken = default);

    /// <summary>
    /// Replaces the document only if it still matches <paramref name="expectedState"/>.
    /// Returns false when another writer changed it first.
    /// </summary>
    Task<bool> UpdateAsync(T entity, Expression<Func<T, bool>> expectedState, CancellationToken cancellationToken = default);

    Task DeleteAsync(T entity, CancellationToken cancellationToken = default);

    /// <summary>
    /// Atomically adds <paramref name="amount"/> to a numeric field of the first document matching
    /// <paramref name="filter"/>. Returns false when no document matched, which lets callers express
    /// guarded updates such as "decrement stock only if enough is left".
    /// </summary>
    Task<bool> IncrementAsync(
        Expression<Func<T, bool>> filter,
        Expression<Func<T, int>> field,
        int amount,
        CancellationToken cancellationToken = default);
}
