using Microsoft.Extensions.DependencyInjection;
using White.Domain;

namespace White.Cqrs.Tests;

public class DomainEventPublishTests
{
    [Fact]
    public async Task PublishAsync_ZeroHandlers_RunsWithoutError()
    {
        var services = new ServiceCollection();
        services.AddScoped<IDispatcher, Dispatcher>();
        var provider = services.BuildServiceProvider();
        var dispatcher = provider.GetRequiredService<IDispatcher>();

        var exception = await Record.ExceptionAsync(() => dispatcher.PublishAsync(new TestEvent()));

        Assert.Null(exception);
    }

    [Fact]
    public async Task PublishAsync_MultipleHandlers_RunsSequentiallyInRegistrationOrder()
    {
        var services = new ServiceCollection();
        services.AddScoped<IDispatcher, Dispatcher>();
        
        var executionOrder = new List<string>();
        services.AddSingleton(executionOrder);
        
        services.AddScoped<IDomainEventHandler<TestEvent>, Handler1>();
        services.AddScoped<IDomainEventHandler<TestEvent>, Handler2>();

        var provider = services.BuildServiceProvider();
        var dispatcher = provider.GetRequiredService<IDispatcher>();

        await dispatcher.PublishAsync(new TestEvent());

        Assert.Equal(["Handler1", "Handler2"], executionOrder);
    }

    [Fact]
    public async Task PublishAsync_PassesCancellationToken()
    {
        var services = new ServiceCollection();
        services.AddScoped<IDispatcher, Dispatcher>();
        services.AddScoped<IDomainEventHandler<TestEvent>, CtHandler>();

        var provider = services.BuildServiceProvider();
        var dispatcher = provider.GetRequiredService<IDispatcher>();

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(() => dispatcher.PublishAsync(new TestEvent(), cts.Token));
    }

    public sealed record TestEvent : IDomainEvent
    {
        public Guid EventId { get; } = Guid.NewGuid();
        public DateTimeOffset OccurredOnUtc { get; } = DateTimeOffset.UtcNow;
    }

    public class Handler1(List<string> executionOrder) : IDomainEventHandler<TestEvent>
    {
        public Task HandleAsync(TestEvent domainEvent, CancellationToken ct = default)
        {
            executionOrder.Add("Handler1");
            return Task.CompletedTask;
        }
    }

    public class Handler2(List<string> executionOrder) : IDomainEventHandler<TestEvent>
    {
        public Task HandleAsync(TestEvent domainEvent, CancellationToken ct = default)
        {
            executionOrder.Add("Handler2");
            return Task.CompletedTask;
        }
    }

    public class CtHandler : IDomainEventHandler<TestEvent>
    {
        public Task HandleAsync(TestEvent domainEvent, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }
    }
}
