# White.Cqrs — API Reference (AI Context)

Namespace: `White.Cqrs`
Package: `White.Cqrs` (depends on `White.Functional`, `White.Domain`, `Microsoft.Extensions.DependencyInjection.Abstractions`)

## Strict Rules
- **DO NOT** use MediatR interfaces (`IRequestHandler`, `INotification`, `IMediator`, `ISender`, `IPublisher`).
- Commands and Queries are **1-to-1** (`SendAsync` / `QueryAsync`); Domain Events are **1-to-many** (`PublishAsync`).
- `IQuery<TResponse>` handlers return `Task<Result<TResponse>>` (never raw `TResponse`).
- `PublishAsync` executes `IDomainEventHandler<TEvent>` instances **sequentially** in DI registration order (EF Core `DbContext` thread-safety).
- `IPipelineBehavior<TRequest, TResponse>` runs sequentially in DI registration order (outermost first) and may short-circuit by returning a `Result` / `Result<T>` without calling `next()`.
- Register behaviors via standard DI (`services.AddScoped(typeof(IPipelineBehavior<,>), typeof(MyBehavior<,>))`); `AddWhiteCqrs` only scans and registers handlers and `IDispatcher`.

## Public API

```csharp
public interface IRequest<TResponse>;

public interface ICommand : IRequest<Result>;
public interface ICommand<TResponse> : IRequest<Result<TResponse>>;
public interface IQuery<TResponse> : IRequest<Result<TResponse>>;

public interface ICommandHandler<in TCommand> where TCommand : ICommand
{
    Task<Result> HandleAsync(TCommand command, CancellationToken ct = default);
}

public interface ICommandHandler<in TCommand, TResponse> where TCommand : ICommand<TResponse>
{
    Task<Result<TResponse>> HandleAsync(TCommand command, CancellationToken ct = default);
}

public interface IQueryHandler<in TQuery, TResponse> where TQuery : IQuery<TResponse>
{
    Task<Result<TResponse>> HandleAsync(TQuery query, CancellationToken ct = default);
}

public interface IDomainEventHandler<in TEvent> where TEvent : IDomainEvent
{
    Task HandleAsync(TEvent domainEvent, CancellationToken ct = default);
}

public delegate Task<TResponse> RequestHandlerDelegate<TResponse>();

public interface IPipelineBehavior<in TRequest, TResponse> where TRequest : IRequest<TResponse>
{
    Task<TResponse> HandleAsync(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct = default);
}

public interface IDispatcher
{
    Task<Result> SendAsync<TCommand>(TCommand command, CancellationToken ct = default) where TCommand : ICommand;
    Task<Result<TResponse>> SendAsync<TResponse>(ICommand<TResponse> command, CancellationToken ct = default);
    Task<Result<TResponse>> QueryAsync<TResponse>(IQuery<TResponse> query, CancellationToken ct = default);
    Task PublishAsync(IDomainEvent domainEvent, CancellationToken ct = default);
}

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddWhiteCqrs(this IServiceCollection services, params Assembly[] assemblies);
}
