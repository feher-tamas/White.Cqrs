using White.Domain;
using White.Functional;

namespace White.Cqrs;

public interface IDispatcher
{
    Task<Result> SendAsync<TCommand>(TCommand command, CancellationToken ct = default)
        where TCommand : ICommand;

    Task<Result<TResponse>> SendAsync<TResponse>(ICommand<TResponse> command, CancellationToken ct = default);

    Task<Result<TResponse>> QueryAsync<TResponse>(IQuery<TResponse> query, CancellationToken ct = default);

    Task PublishAsync(IDomainEvent domainEvent, CancellationToken ct = default);
}
