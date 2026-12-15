using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using White.Domain;
using White.Functional;

namespace White.Cqrs;

public sealed class Dispatcher(IServiceProvider serviceProvider) : IDispatcher
{
    private static readonly ConcurrentDictionary<Type, object> CommandWrappers = new();
    private static readonly ConcurrentDictionary<Type, object> QueryWrappers = new();
    private static readonly ConcurrentDictionary<Type, object> EventWrappers = new();

    public Task<Result> SendAsync<TCommand>(TCommand command, CancellationToken ct = default)
        where TCommand : ICommand
    {
        ArgumentNullException.ThrowIfNull(command);

        var handler = serviceProvider.GetService<ICommandHandler<TCommand>>()
            ?? throw new InvalidOperationException($"No handler registered for command type {typeof(TCommand).Name}.");

        var behaviors = serviceProvider.GetServices<IPipelineBehavior<TCommand, Result>>();

        RequestHandlerDelegate<Result> next = () => handler.HandleAsync(command, ct);

        foreach (var behavior in behaviors.Reverse())
        {
            var currentNext = next;
            next = () => behavior.HandleAsync(command, currentNext, ct);
        }

        return next();
    }

    public Task<Result<TResponse>> SendAsync<TResponse>(ICommand<TResponse> command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var wrapper = (CommandHandlerWrapper<TResponse>)CommandWrappers.GetOrAdd(
            command.GetType(),
            t => Activator.CreateInstance(typeof(CommandHandlerWrapperImpl<,>).MakeGenericType(t, typeof(TResponse)))!);

        return wrapper.HandleAsync(command, serviceProvider, ct);
    }

    public Task<Result<TResponse>> QueryAsync<TResponse>(IQuery<TResponse> query, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var wrapper = (QueryHandlerWrapper<TResponse>)QueryWrappers.GetOrAdd(
            query.GetType(),
            t => Activator.CreateInstance(typeof(QueryHandlerWrapperImpl<,>).MakeGenericType(t, typeof(TResponse)))!);

        return wrapper.HandleAsync(query, serviceProvider, ct);
    }

    public async Task PublishAsync(IDomainEvent domainEvent, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        var wrapper = (DomainEventHandlerWrapper)EventWrappers.GetOrAdd(
            domainEvent.GetType(),
            t => Activator.CreateInstance(typeof(DomainEventHandlerWrapperImpl<>).MakeGenericType(t))!);

        await wrapper.HandleAsync(domainEvent, serviceProvider, ct).ConfigureAwait(false);
    }

    private abstract class CommandHandlerWrapper<TResponse>
    {
        public abstract Task<Result<TResponse>> HandleAsync(ICommand<TResponse> command, IServiceProvider serviceProvider, CancellationToken ct);
    }

    private sealed class CommandHandlerWrapperImpl<TCommand, TResponse> : CommandHandlerWrapper<TResponse>
        where TCommand : ICommand<TResponse>
    {
        public override Task<Result<TResponse>> HandleAsync(ICommand<TResponse> command, IServiceProvider serviceProvider, CancellationToken ct)
        {
            var typedCommand = (TCommand)command;
            var handler = serviceProvider.GetService<ICommandHandler<TCommand, TResponse>>()
                ?? throw new InvalidOperationException($"No handler registered for command type {typeof(TCommand).Name}.");

            var behaviors = serviceProvider.GetServices<IPipelineBehavior<TCommand, Result<TResponse>>>();

            RequestHandlerDelegate<Result<TResponse>> next = () => handler.HandleAsync(typedCommand, ct);

            foreach (var behavior in behaviors.Reverse())
            {
                var currentNext = next;
                next = () => behavior.HandleAsync(typedCommand, currentNext, ct);
            }

            return next();
        }
    }

    private abstract class QueryHandlerWrapper<TResponse>
    {
        public abstract Task<Result<TResponse>> HandleAsync(IQuery<TResponse> query, IServiceProvider serviceProvider, CancellationToken ct);
    }

    private sealed class QueryHandlerWrapperImpl<TQuery, TResponse> : QueryHandlerWrapper<TResponse>
        where TQuery : IQuery<TResponse>
    {
        public override Task<Result<TResponse>> HandleAsync(IQuery<TResponse> query, IServiceProvider serviceProvider, CancellationToken ct)
        {
            var typedQuery = (TQuery)query;
            var handler = serviceProvider.GetService<IQueryHandler<TQuery, TResponse>>()
                ?? throw new InvalidOperationException($"No handler registered for query type {typeof(TQuery).Name}.");

            var behaviors = serviceProvider.GetServices<IPipelineBehavior<TQuery, Result<TResponse>>>();

            RequestHandlerDelegate<Result<TResponse>> next = () => handler.HandleAsync(typedQuery, ct);

            foreach (var behavior in behaviors.Reverse())
            {
                var currentNext = next;
                next = () => behavior.HandleAsync(typedQuery, currentNext, ct);
            }

            return next();
        }
    }

    private abstract class DomainEventHandlerWrapper
    {
        public abstract Task HandleAsync(IDomainEvent domainEvent, IServiceProvider serviceProvider, CancellationToken ct);
    }

    private sealed class DomainEventHandlerWrapperImpl<TEvent> : DomainEventHandlerWrapper
        where TEvent : IDomainEvent
    {
        public override async Task HandleAsync(IDomainEvent domainEvent, IServiceProvider serviceProvider, CancellationToken ct)
        {
            var typedEvent = (TEvent)domainEvent;
            var handlers = serviceProvider.GetServices<IDomainEventHandler<TEvent>>();

            foreach (var handler in handlers)
            {
                await handler.HandleAsync(typedEvent, ct).ConfigureAwait(false);
            }
        }
    }
}
