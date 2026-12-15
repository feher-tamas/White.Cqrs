using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using White.Domain;
using White.Functional;

namespace White.Cqrs.Tests;

public class ServiceCollectionExtensionsTests
{
    [Fact]
    public void AddWhiteCqrs_RegistersDispatcherAsScoped()
    {
        var services = new ServiceCollection();
        
        services.AddWhiteCqrs(typeof(ServiceCollectionExtensionsTests).Assembly);
        
        var descriptor = services.FirstOrDefault(d => d.ServiceType == typeof(IDispatcher));
        Assert.NotNull(descriptor);
        Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
        Assert.Equal(typeof(Dispatcher), descriptor.ImplementationType);
    }

    [Fact]
    public void AddWhiteCqrs_RegistersHandlersFromAssembly()
    {
        var services = new ServiceCollection();
        
        services.AddWhiteCqrs(typeof(ServiceCollectionExtensionsTests).Assembly);
        
        var provider = services.BuildServiceProvider();

        using var scope = provider.CreateScope();
        var scopedProvider = scope.ServiceProvider;

        Assert.NotNull(scopedProvider.GetService<ICommandHandler<ScannedCommand>>());
        Assert.NotNull(scopedProvider.GetService<ICommandHandler<ScannedCommandWithResponse, string>>());
        Assert.NotNull(scopedProvider.GetService<IQueryHandler<ScannedQuery, string>>());
        Assert.NotNull(scopedProvider.GetService<IDomainEventHandler<ScannedEvent>>());
    }

    [Fact]
    public void AddWhiteCqrs_IgnoresAbstractAndOpenGenericClasses()
    {
        var services = new ServiceCollection();
        
        services.AddWhiteCqrs(typeof(ServiceCollectionExtensionsTests).Assembly);
        
        var abstractHandlerDescriptor = services.FirstOrDefault(d => d.ImplementationType == typeof(AbstractCommandHandler));
        var openGenericHandlerDescriptor = services.FirstOrDefault(d => d.ImplementationType?.Name.Contains("OpenGenericCommandHandler") == true);

        Assert.Null(abstractHandlerDescriptor);
        Assert.Null(openGenericHandlerDescriptor);
    }

    // Test types for scanning
    public record ScannedCommand : ICommand;
    public class ScannedCommandHandler : ICommandHandler<ScannedCommand>
    {
        public Task<Result> HandleAsync(ScannedCommand command, CancellationToken ct = default) => Task.FromResult(Result.Success());
    }

    public record ScannedCommandWithResponse : ICommand<string>;
    public class ScannedCommandWithResponseHandler : ICommandHandler<ScannedCommandWithResponse, string>
    {
        public Task<Result<string>> HandleAsync(ScannedCommandWithResponse command, CancellationToken ct = default) => Task.FromResult(Result.Success("Ok"));
    }

    public record ScannedQuery : IQuery<string>;
    public class ScannedQueryHandler : IQueryHandler<ScannedQuery, string>
    {
        public Task<Result<string>> HandleAsync(ScannedQuery query, CancellationToken ct = default) => Task.FromResult(Result.Success("Ok"));
    }

    public record ScannedEvent : IDomainEvent
    {
        public Guid EventId { get; } = Guid.NewGuid();
        public DateTimeOffset OccurredOnUtc { get; } = DateTimeOffset.UtcNow;
    }
    public class ScannedEventHandler : IDomainEventHandler<ScannedEvent>
    {
        public Task HandleAsync(ScannedEvent domainEvent, CancellationToken ct = default) => Task.CompletedTask;
    }

    public abstract class AbstractCommandHandler : ICommandHandler<ScannedCommand>
    {
        public abstract Task<Result> HandleAsync(ScannedCommand command, CancellationToken ct = default);
    }

    public class OpenGenericCommandHandler<T> : ICommandHandler<ScannedCommand>
    {
        public Task<Result> HandleAsync(ScannedCommand command, CancellationToken ct = default) => Task.FromResult(Result.Success());
    }
}
