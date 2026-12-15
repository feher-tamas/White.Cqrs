using Microsoft.Extensions.DependencyInjection;
using White.Functional;

namespace White.Cqrs.Tests;

public class PipelineBehaviorTests
{
    [Fact]
    public async Task SendAsync_ICommand_ExecutesBehaviorsInOrder()
    {
        var services = new ServiceCollection();
        services.AddScoped<IDispatcher, Dispatcher>();
        
        var executionOrder = new List<string>();
        services.AddSingleton(executionOrder);
        
        services.AddScoped<IPipelineBehavior<TestCommand, Result>, Behavior1<TestCommand, Result>>();
        services.AddScoped<IPipelineBehavior<TestCommand, Result>, Behavior2<TestCommand, Result>>();
        services.AddScoped<ICommandHandler<TestCommand>, TestCommandHandler>();

        var provider = services.BuildServiceProvider();
        var dispatcher = provider.GetRequiredService<IDispatcher>();

        await dispatcher.SendAsync(new TestCommand());

        Assert.Equal(
        [
            "Behavior1-Before",
            "Behavior2-Before",
            "Handler",
            "Behavior2-After",
            "Behavior1-After"
        ], executionOrder);
    }

    [Fact]
    public async Task SendAsync_ICommand_ShortCircuits()
    {
        var services = new ServiceCollection();
        services.AddScoped<IDispatcher, Dispatcher>();
        
        var executionOrder = new List<string>();
        services.AddSingleton(executionOrder);
        
        services.AddScoped<IPipelineBehavior<TestCommand, Result>, ShortCircuitBehavior<TestCommand, Result>>();
        services.AddScoped<IPipelineBehavior<TestCommand, Result>, Behavior1<TestCommand, Result>>();
        services.AddScoped<ICommandHandler<TestCommand>, TestCommandHandler>();

        var provider = services.BuildServiceProvider();
        var dispatcher = provider.GetRequiredService<IDispatcher>();

        var result = await dispatcher.SendAsync(new TestCommand());

        Assert.True(result.IsFailure);
        Assert.Equal(Error.Validation("ShortCircuit", "Stopped"), result.Error);
        Assert.Equal(["ShortCircuit-Executed"], executionOrder);
    }

    [Fact]
    public async Task SendAsync_ICommandTResponse_ExecutesBehaviorsInOrder()
    {
        var services = new ServiceCollection();
        services.AddScoped<IDispatcher, Dispatcher>();
        
        var executionOrder = new List<string>();
        services.AddSingleton(executionOrder);
        
        services.AddScoped<IPipelineBehavior<TestCommandWithResponse, Result<string>>, Behavior1<TestCommandWithResponse, Result<string>>>();
        services.AddScoped<IPipelineBehavior<TestCommandWithResponse, Result<string>>, Behavior2<TestCommandWithResponse, Result<string>>>();
        services.AddScoped<ICommandHandler<TestCommandWithResponse, string>, TestCommandWithResponseHandler>();

        var provider = services.BuildServiceProvider();
        var dispatcher = provider.GetRequiredService<IDispatcher>();

        await dispatcher.SendAsync(new TestCommandWithResponse());

        Assert.Equal(
        [
            "Behavior1-Before",
            "Behavior2-Before",
            "Handler",
            "Behavior2-After",
            "Behavior1-After"
        ], executionOrder);
    }

    [Fact]
    public async Task QueryAsync_IQueryTResponse_ExecutesBehaviorsInOrder()
    {
        var services = new ServiceCollection();
        services.AddScoped<IDispatcher, Dispatcher>();
        
        var executionOrder = new List<string>();
        services.AddSingleton(executionOrder);
        
        services.AddScoped<IPipelineBehavior<TestQuery, Result<string>>, Behavior1<TestQuery, Result<string>>>();
        services.AddScoped<IPipelineBehavior<TestQuery, Result<string>>, Behavior2<TestQuery, Result<string>>>();
        services.AddScoped<IQueryHandler<TestQuery, string>, TestQueryHandler>();

        var provider = services.BuildServiceProvider();
        var dispatcher = provider.GetRequiredService<IDispatcher>();

        await dispatcher.QueryAsync(new TestQuery());

        Assert.Equal(
        [
            "Behavior1-Before",
            "Behavior2-Before",
            "Handler",
            "Behavior2-After",
            "Behavior1-After"
        ], executionOrder);
    }

    public record TestCommand : ICommand;
    public class TestCommandHandler(List<string> executionOrder) : ICommandHandler<TestCommand>
    {
        public Task<Result> HandleAsync(TestCommand command, CancellationToken ct = default)
        {
            executionOrder.Add("Handler");
            return Task.FromResult(Result.Success());
        }
    }

    public record TestCommandWithResponse : ICommand<string>;
    public class TestCommandWithResponseHandler(List<string> executionOrder) : ICommandHandler<TestCommandWithResponse, string>
    {
        public Task<Result<string>> HandleAsync(TestCommandWithResponse command, CancellationToken ct = default)
        {
            executionOrder.Add("Handler");
            return Task.FromResult(Result.Success("Ok"));
        }
    }

    public record TestQuery : IQuery<string>;
    public class TestQueryHandler(List<string> executionOrder) : IQueryHandler<TestQuery, string>
    {
        public Task<Result<string>> HandleAsync(TestQuery query, CancellationToken ct = default)
        {
            executionOrder.Add("Handler");
            return Task.FromResult(Result.Success("Ok"));
        }
    }

    public class Behavior1<TRequest, TResponse>(List<string> executionOrder) : IPipelineBehavior<TRequest, TResponse>
        where TRequest : IRequest<TResponse>
    {
        public async Task<TResponse> HandleAsync(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct = default)
        {
            executionOrder.Add("Behavior1-Before");
            var response = await next();
            executionOrder.Add("Behavior1-After");
            return response;
        }
    }

    public class Behavior2<TRequest, TResponse>(List<string> executionOrder) : IPipelineBehavior<TRequest, TResponse>
        where TRequest : IRequest<TResponse>
    {
        public async Task<TResponse> HandleAsync(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct = default)
        {
            executionOrder.Add("Behavior2-Before");
            var response = await next();
            executionOrder.Add("Behavior2-After");
            return response;
        }
    }

    public class ShortCircuitBehavior<TRequest, TResponse>(List<string> executionOrder) : IPipelineBehavior<TRequest, TResponse>
        where TRequest : IRequest<TResponse>
    {
        public Task<TResponse> HandleAsync(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct = default)
        {
            executionOrder.Add("ShortCircuit-Executed");
            
            if (typeof(TResponse) == typeof(Result))
            {
                return Task.FromResult((TResponse)(object)Result.Failure(Error.Validation("ShortCircuit", "Stopped")));
            }
            
            throw new NotImplementedException();
        }
    }
}
