using ECommerce.Application.Interfaces.Persistence;
using MongoDB.Driver;

namespace ECommerce.Infrastructure.Persistence;

public sealed class MongoUnitOfWork : IUnitOfWork
{
    private readonly MongoContext _context;
    private readonly MongoSessionContext _sessionContext;

    public MongoUnitOfWork(MongoContext context, MongoSessionContext sessionContext)
    {
        _context = context;
        _sessionContext = sessionContext;
    }

    public bool SupportsTransactions => _context.SupportsTransactions;

    public async Task<TResult> ExecuteAsync<TResult>(Func<CancellationToken, Task<TResult>> work, CancellationToken cancellationToken = default)
    {
        // Nested calls join the outer transaction.
        if (!SupportsTransactions || _sessionContext.Session is not null)
            return await work(cancellationToken);

        using var session = await _context.Client.StartSessionAsync(cancellationToken: cancellationToken);
        _sessionContext.Session = session;

        try
        {
            // WithTransactionAsync retries the body on TransientTransactionError (e.g. a write conflict
            // with a concurrent order) and the commit on UnknownTransactionCommitResult.
            return await session.WithTransactionAsync(
                (_, ct) => work(ct),
                new TransactionOptions(readConcern: ReadConcern.Snapshot, writeConcern: WriteConcern.WMajority),
                cancellationToken);
        }
        finally
        {
            _sessionContext.Session = null;
        }
    }
}
