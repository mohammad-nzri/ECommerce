using ECommerce.SharedKernel.Mediator;
using Microsoft.Extensions.DependencyInjection;

namespace ECommerce.UnitTests.SharedKernel;

public class MediatorTests
{
    public sealed record Ping(string Message) : IRequest<string>;

    public sealed record Unhandled : IRequest<int>;

    public sealed record SomethingHappened : INotification;

    public sealed class PingHandler : IRequestHandler<Ping, string>
    {
        public Task<string> Handle(Ping request, CancellationToken cancellationToken) => Task.FromResult($"pong: {request.Message}");
    }

    public sealed class Recorder
    {
        public List<string> Calls { get; } = [];
    }

    public sealed class FirstListener(Recorder recorder) : INotificationHandler<SomethingHappened>
    {
        public Task Handle(SomethingHappened notification, CancellationToken cancellationToken)
        {
            recorder.Calls.Add("first");
            return Task.CompletedTask;
        }
    }

    public sealed class SecondListener(Recorder recorder) : INotificationHandler<SomethingHappened>
    {
        public Task Handle(SomethingHappened notification, CancellationToken cancellationToken)
        {
            recorder.Calls.Add("second");
            return Task.CompletedTask;
        }
    }

    private static IServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddSingleton<Recorder>();
        services.AddMediator(typeof(MediatorTests).Assembly);
        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task Send_routes_to_the_registered_handler()
    {
        using var scope = BuildProvider().CreateScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

        (await mediator.Send(new Ping("hi"))).Should().Be("pong: hi");
    }

    [Fact]
    public async Task Publish_reaches_every_handler()
    {
        var provider = BuildProvider();
        using var scope = provider.CreateScope();

        await scope.ServiceProvider.GetRequiredService<IMediator>().Publish(new SomethingHappened());

        provider.GetRequiredService<Recorder>().Calls.Should().BeEquivalentTo("first", "second");
    }

    [Fact]
    public async Task Send_without_a_handler_throws()
    {
        using var scope = BuildProvider().CreateScope();

        var act = () => scope.ServiceProvider.GetRequiredService<IMediator>().Send(new Unhandled());

        await act.Should().ThrowAsync<HandlerNotFoundException>();
    }
}
