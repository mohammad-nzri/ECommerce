using ECommerce.Infrastructure.Seeding;

namespace ECommerce.UnitTests.Infrastructure;

public class SeedOptionsTests
{
    [Fact]
    public void Sample_data_is_off_unless_configured()
    {
        var options = new SeedOptions();

        options.SampleData.Should().BeFalse();
        options.CustomerEmail.Should().BeEmpty();
        options.AdminPassword.Should().BeEmpty();
    }
}
