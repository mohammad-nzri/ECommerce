using MongoDB.Driver;

namespace ECommerce.Infrastructure.Persistence;

/// <summary>
/// Holds the session of the transaction running in the current scope, if any.
/// </summary>
public sealed class MongoSessionContext
{
    public IClientSessionHandle? Session { get; set; }
}
