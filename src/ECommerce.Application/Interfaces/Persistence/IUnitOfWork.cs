namespace ECommerce.Application.Interfaces.Persistence;

/// <summary>
/// Runs a block of repository calls atomically when the database supports multi-document transactions.
/// </summary>
public interface IUnitOfWork
{
    /// <summary>
    /// False when the database is a standalone server. Callers that change several documents
    /// must then compensate on failure themselves.
    /// </summary>
    bool SupportsTransactions { get; }

    Task<TResult> ExecuteAsync<TResult>(Func<CancellationToken, Task<TResult>> work, CancellationToken cancellationToken = default);
}
