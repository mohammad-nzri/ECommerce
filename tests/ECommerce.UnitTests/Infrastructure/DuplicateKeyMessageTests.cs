using ECommerce.Domain.Entities;
using ECommerce.Infrastructure.Repositories;

namespace ECommerce.UnitTests.Infrastructure;

public class DuplicateKeyMessageTests
{
    [Theory]
    [InlineData("E11000 duplicate key error collection: shop.orders index: orderNumber_1 dup key: { orderNumber: \"ORD-1\" }", "orderNumber_1")]
    [InlineData("E11000 duplicate key error collection: shop.orders index: ux_orders_user_idempotency_key dup key: { userId: \"u\" }", "ux_orders_user_idempotency_key")]
    [InlineData("something else", null)]
    [InlineData(null, null)]
    public void The_index_name_is_read_from_the_server_message(string? message, string? expected) =>
        MongoRepository<Order>.IndexNameOf(message).Should().Be(expected);
}
