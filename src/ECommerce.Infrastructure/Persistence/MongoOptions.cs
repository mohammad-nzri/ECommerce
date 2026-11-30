namespace ECommerce.Infrastructure.Persistence;

public sealed class MongoOptions
{
    public const string SectionName = "Mongo";

    public string ConnectionString { get; set; } = "mongodb://localhost:27017";

    public string Database { get; set; } = "ecommerce";

    /// <summary>
    /// Set to false to disable multi-document transactions even when the server supports them.
    /// When left on, transactions are used only if the server is a replica set.
    /// </summary>
    public bool UseTransactions { get; set; } = true;
}
