using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;

namespace ECommerce.Infrastructure.Persistence;

/// <summary>
/// Owns the single <see cref="MongoClient"/> of the process.
/// </summary>
public sealed class MongoContext
{
    private readonly MongoOptions _options;
    private bool? _supportsTransactions;

    public MongoContext(IOptions<MongoOptions> options)
    {
        _options = options.Value;
        MongoMappings.Register();

        var settings = MongoClientSettings.FromConnectionString(_options.ConnectionString);
        settings.ServerSelectionTimeout = TimeSpan.FromSeconds(10);

        Client = new MongoClient(settings);
        Database = Client.GetDatabase(_options.Database);
    }

    public IMongoClient Client { get; }

    public IMongoDatabase Database { get; }

    public bool SupportsTransactions => _supportsTransactions ?? false;

    public IMongoCollection<T> GetCollection<T>() => Database.GetCollection<T>(CollectionNames.For<T>());

    /// <summary>
    /// Asks the server whether it is part of a replica set; standalone servers can't run transactions.
    /// </summary>
    public async Task<bool> DetectTransactionSupportAsync(CancellationToken cancellationToken)
    {
        if (!_options.UseTransactions)
        {
            _supportsTransactions = false;
            return false;
        }

        var hello = await Client.GetDatabase("admin")
            .RunCommandAsync<BsonDocument>(new BsonDocument("hello", 1), cancellationToken: cancellationToken);

        _supportsTransactions = hello.Contains("setName");
        return _supportsTransactions.Value;
    }
}
