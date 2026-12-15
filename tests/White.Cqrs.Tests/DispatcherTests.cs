using Microsoft.Extensions.DependencyInjection;
using White.Domain;
using White.Functional;

namespace White.Cqrs.Tests;

public class DispatcherTests
{
    private readonly IServiceCollection _services;

    public DispatcherTests()
    {
        _services = new ServiceCollection();
        _services.AddScoped<IDispatcher, Dispatcher>();
    }

    [Fact]
    public async Task SendAsync_ICommand_Success()
    {
        _services.AddScoped<ICommandHandler<TestCommand>, TestCommandHandler>();
        var provider = _services.BuildServiceProvider();
        var dispatcher = provider.GetRequiredService<IDispatcher>();

        var result = await dispatcher.SendAsync(new TestCommand());

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task SendAsync_ICommand_Failure()
    {
        _services.AddScoped<ICommandHandler<TestCommandFail>, TestCommandFailHandler>();
        var provider = _services.BuildServiceProvider();
        var dispatcher = provider.GetRequiredService<IDispatcher>();

        var result = await dispatcher.SendAsync(new TestCommandFail());

        Assert.True(result.IsFailure);
    }

    [Fact]
    public async Task SendAsync_ICommandTResponse_Success()
    {
        _services.AddScoped<ICommandHandler<TestCommandWithResponse, string>, TestCommandWithResponseHandler>();
        var provider = _services.BuildServiceProvider();
        var dispatcher = provider.GetRequiredService<IDispatcher>();

        var result = await dispatcher.SendAsync(new TestCommandWithResponse());

        Assert.True(result.IsSuccess);
        Assert.Equal("Success", result.Value);
    }

    [Fact]
    public async Task SendAsync_ICommandTResponse_Failure()
    {
        _services.AddScoped<ICommandHandler<TestCommandWithResponseFail, string>, TestCommandWithResponseFailHandler>();
        var provider = _services.BuildServiceProvider();
        var dispatcher = provider.GetRequiredService<IDispatcher>();

        var result = await dispatcher.SendAsync(new TestCommandWithResponseFail());

        Assert.True(result.IsFailure);
    }

    [Fact]
    public async Task QueryAsync_IQueryTResponse_Success()
    {
        _services.AddScoped<IQueryHandler<TestQuery, string>, TestQueryHandler>();
        var provider = _services.BuildServiceProvider();
        var dispatcher = provider.GetRequiredService<IDispatcher>();

        var result = await dispatcher.QueryAsync(new TestQuery());

        Assert.True(result.IsSuccess);
        Assert.Equal("Data", result.Value);
    }

    [Fact]
    public async Task QueryAsync_IQueryTResponse_NotFound()
    {
        _services.AddScoped<IQueryHandler<TestQueryNotFound, string>, TestQueryNotFoundHandler>();
        var provider = _services.BuildServiceProvider();
        var dispatcher = provider.GetRequiredService<IDispatcher>();

        var result = await dispatcher.QueryAsync(new TestQueryNotFound());

        Assert.True(result.IsFailure);
        Assert.Equal(Error.NotFound("Test.NotFound", "Not found"), result.Error);
    }

    [Fact]
    public async Task SendAsync_NullArgument_ThrowsArgumentNullException()
    {
        var provider = _services.BuildServiceProvider();
        var dispatcher = provider.GetRequiredService<IDispatcher>();

        await Assert.ThrowsAsync<ArgumentNullException>(() => dispatcher.SendAsync((ICommand)null!));
    }

    [Fact]
    public async Task SendAsync_MissingHandler_ThrowsInvalidOperationException()
    {
        var provider = _services.BuildServiceProvider();
        var dispatcher = provider.GetRequiredService<IDispatcher>();

        await Assert.ThrowsAsync<InvalidOperationException>(() => dispatcher.SendAsync(new TestCommand()));
    }

    [Fact]
    public async Task CancellationToken_PassedToHandler()
    {
        _services.AddScoped<ICommandHandler<TestCommandCt>, TestCommandCtHandler>();
        var provider = _services.BuildServiceProvider();
        var dispatcher = provider.GetRequiredService<IDispatcher>();

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(() => dispatcher.SendAsync(new TestCommandCt(), cts.Token));
    }

    // Test classes
    public record TestCommand : ICommand;
    public class TestCommandHandler : ICommandHandler<TestCommand>
    {
        public Task<Result> HandleAsync(TestCommand command, CancellationToken ct = default) => Task.FromResult(Result.Success());
    }

    public record TestCommandFail : ICommand;
    public class TestCommandFailHandler : ICommandHandler<TestCommandFail>
    {
        public Task<Result> HandleAsync(TestCommandFail command, CancellationToken ct = default) => Task.FromResult(Result.Failure(Error.Validation("Test.Error", "Error")));
    }

    public record TestCommandWithResponse : ICommand<string>;
    public class TestCommandWithResponseHandler : ICommandHandler<TestCommandWithResponse, string>
    {
        public Task<Result<string>> HandleAsync(TestCommandWithResponse command, CancellationToken ct = default) => Task.FromResult(Result.Success("Success"));
    }

    public record TestCommandWithResponseFail : ICommand<string>;
    public class TestCommandWithResponseFailHandler : ICommandHandler<TestCommandWithResponseFail, string>
    {
        public Task<Result<string>> HandleAsync(TestCommandWithResponseFail command, CancellationToken ct = default) => Task.FromResult(Result<string>.Failure(Error.Validation("Test.Error", "Error")));
    }

    public record TestQuery : IQuery<string>;
    public class TestQueryHandler : IQueryHandler<TestQuery, string>
    {
        public Task<Result<string>> HandleAsync(TestQuery query, CancellationToken ct = default) => Task.FromResult(Result.Success("Data"));
    }

    public record TestQueryNotFound : IQuery<string>;
    public class TestQueryNotFoundHandler : IQueryHandler<TestQueryNotFound, string>
    {
        public Task<Result<string>> HandleAsync(TestQueryNotFound query, CancellationToken ct = default) => Task.FromResult(Result<string>.Failure(Error.NotFound("Test.NotFound", "Not found")));
    }

    public record TestCommandCt : ICommand;
    public class TestCommandCtHandler : ICommandHandler<TestCommandCt>
    {
        public Task<Result> HandleAsync(TestCommandCt command, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            return Task.FromResult(Result.Success());
        }
    }
}
