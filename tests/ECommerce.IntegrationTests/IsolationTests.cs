using ECommerce.IntegrationTests.Infrastructure;
using MongoDB.Driver;

namespace ECommerce.IntegrationTests;

/// <summary>
/// Each test class instance gets its own database, named after the run, and removes it afterwards.
/// </summary>
public class IsolationTests : IntegrationTestBase
{
    public IsolationTests(MongoFixture mongo) : base(mongo)
    {
    }

    [SkippableFact]
    public async Task Each_factory_uses_a_run_scoped_database_that_is_dropped_on_dispose()
    {
        SkipWhenMongoIsUnavailable();
        var name = Mongo.CreateDatabaseName();
        name.Should().StartWith(Mongo.RunPrefix);
        name.Length.Should().BeLessThan(64);

        using (var factory = new ApiFactory(Mongo.ConnectionString!, name))
        {
            using var client = factory.CreateClient();
            (await client.GetAsync("/health")).IsSuccessStatusCode.Should().BeTrue();
            (await Mongo.ListRunDatabasesAsync()).Should().Contain(name);
            (await factory.Collection("products").CountDocumentsAsync(FilterDefinition<MongoDB.Bson.BsonDocument>.Empty)).Should().Be(12);
        }

        (await Mongo.ListRunDatabasesAsync()).Should().NotContain(name);
    }

    [SkippableFact]
    public void Test_classes_do_not_share_a_database()
    {
        SkipWhenMongoIsUnavailable();

        Factory.DatabaseName.Should().StartWith(Mongo.RunPrefix);
        Mongo.CreateDatabaseName().Should().NotBe(Factory.DatabaseName);
    }
}
