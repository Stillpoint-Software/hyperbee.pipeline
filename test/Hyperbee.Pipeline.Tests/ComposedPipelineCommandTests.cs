using System.Threading.Tasks;
using Hyperbee.Pipeline.Commands;
using Hyperbee.Pipeline.Context;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Hyperbee.Pipeline.Tests;

// Commands that inject a composed factory with the documented transaction profile inside an event profile.
// Each test asserts the ordered log of what happened: a write must never be committed, or its event
// published, unless the pipeline succeeded.

[TestClass]
public class ComposedPipelineCommandTests
{
    // Success

    [TestMethod]
    public async Task Command_should_commit_then_publish_when_successful()
    {
        using var test = new TestScope();

        var result = await test.Get<ICreateOrderCommand>().ExecuteAsync( new CreateOrder( "a" ) );

        Assert.IsTrue( result.Context.Success );
        Assert.AreEqual( new Order( "a" ), result.Result );
        test.AssertLog( "begin", "build", "save", "commit", "publish" );
    }

    [TestMethod]
    public async Task Procedure_should_commit_then_publish_when_successful()
    {
        using var test = new TestScope();

        var result = await test.Get<ICancelOrderCommand>().ExecuteAsync( "a" );

        Assert.IsTrue( result.Context.Success );
        test.AssertLog( "begin", "delete", "commit", "publish" );
    }

    // Errors

    [TestMethod]
    public async Task Command_should_roll_back_when_step_throws()
    {
        using var test = new TestScope();
        test.On["save"] = _ => throw new InvalidOperationException( "save failed" );

        var result = await test.Get<ICreateOrderCommand>().ExecuteAsync( new CreateOrder( "a" ) );

        Assert.IsInstanceOfType<InvalidOperationException>( result.Context.Exception );
        Assert.IsNull( result.Result );
        test.AssertLog( "begin", "build", "save", "rollback" );
    }

    [TestMethod]
    public async Task Command_should_not_publish_when_commit_throws()
    {
        using var test = new TestScope();
        test.On["committing"] = _ => throw new InvalidOperationException( "commit failed" );

        var result = await test.Get<ICreateOrderCommand>().ExecuteAsync( new CreateOrder( "a" ) );

        Assert.IsInstanceOfType<InvalidOperationException>( result.Context.Exception );
        test.AssertLog( "begin", "build", "save", "rollback" );
    }

    [TestMethod]
    public async Task Procedure_should_roll_back_when_step_throws()
    {
        using var test = new TestScope();
        test.On["delete"] = _ => throw new InvalidOperationException( "delete failed" );

        var result = await test.Get<ICancelOrderCommand>().ExecuteAsync( "a" );

        Assert.IsInstanceOfType<InvalidOperationException>( result.Context.Exception );
        test.AssertLog( "begin", "delete", "rollback" );
    }

    // Cancellation

    [TestMethod]
    public async Task Command_should_not_run_steps_when_token_is_already_canceled()
    {
        using var test = new TestScope();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var result = await test.Get<ICreateOrderCommand>().ExecuteAsync( new CreateOrder( "a" ), cts.Token );

        Assert.IsTrue( result.Context.IsCanceled );
        Assert.IsFalse( result.Context.Success );
        test.AssertLog(); // the unit of work observes the token, so no transaction begins
    }

    [TestMethod]
    public async Task Command_should_roll_back_and_skip_remaining_steps_when_token_is_canceled_between_steps()
    {
        using var test = new TestScope();
        using var cts = new CancellationTokenSource();
        test.On["build"] = _ => cts.Cancel();

        var result = await test.Get<ICreateOrderCommand>().ExecuteAsync( new CreateOrder( "a" ), cts.Token );

        Assert.IsTrue( result.Context.IsCanceled );
        Assert.IsFalse( result.Context.IsError );
        test.AssertLog( "begin", "build", "rollback" );
    }

    [TestMethod]
    public async Task Command_should_roll_back_when_token_is_canceled_during_last_step()
    {
        // the last step returns normally, so nothing throws through the transaction wrap
        using var test = new TestScope();
        using var cts = new CancellationTokenSource();
        test.On["save"] = _ => cts.Cancel();

        var result = await test.Get<ICreateOrderCommand>().ExecuteAsync( new CreateOrder( "a" ), cts.Token );

        Assert.IsTrue( result.Context.IsCanceled );
        Assert.IsFalse( result.Context.IsError );
        test.AssertLog( "begin", "build", "save", "rollback" );
    }

    [TestMethod]
    public async Task Command_should_roll_back_when_step_throws_for_canceled_token()
    {
        using var test = new TestScope();
        using var cts = new CancellationTokenSource();
        test.On["save"] = context =>
        {
            cts.Cancel();
            context.CancellationToken.ThrowIfCancellationRequested();
        };

        var result = await test.Get<ICreateOrderCommand>().ExecuteAsync( new CreateOrder( "a" ), cts.Token );

        Assert.IsTrue( result.Context.IsCanceled );
        Assert.IsInstanceOfType<OperationCanceledException>( result.Context.Exception );
        test.AssertLog( "begin", "build", "save", "rollback" );
    }

    [TestMethod]
    public async Task Command_should_roll_back_when_token_is_canceled_while_committing()
    {
        // cancellation arrives after the context.Success check
        using var test = new TestScope();
        using var cts = new CancellationTokenSource();
        test.On["committing"] = _ => cts.Cancel();

        var result = await test.Get<ICreateOrderCommand>().ExecuteAsync( new CreateOrder( "a" ), cts.Token );

        Assert.IsTrue( result.Context.IsCanceled );
        test.AssertLog( "begin", "build", "save", "rollback" );
    }

    [TestMethod]
    public async Task Command_should_roll_back_and_return_value_when_step_cancels_with_value()
    {
        using var test = new TestScope();
        test.On["save"] = context => context.CancelAfter( new Order( "existing" ) );

        var result = await test.Get<ICreateOrderCommand>().ExecuteAsync( new CreateOrder( "a" ) );

        Assert.IsTrue( result.Context.IsCanceled );
        Assert.AreEqual( new Order( "existing" ), result.Result );
        test.AssertLog( "begin", "build", "save", "rollback" );
    }

    [TestMethod]
    public async Task Procedure_should_roll_back_when_token_is_canceled_during_last_step()
    {
        using var test = new TestScope();
        using var cts = new CancellationTokenSource();
        test.On["delete"] = _ => cts.Cancel();

        var result = await test.Get<ICancelOrderCommand>().ExecuteAsync( "a", cts.Token );

        Assert.IsTrue( result.Context.IsCanceled );
        test.AssertLog( "begin", "delete", "rollback" );
    }

    // Composed commands: each command applies its own profiles

    [TestMethod]
    public async Task Composed_command_should_apply_profiles_of_each_command()
    {
        using var test = new TestScope();

        var result = await test.Get<ICheckoutCommand>().ExecuteAsync( new CreateOrder( "a" ) );

        Assert.IsTrue( result.Context.Success );
        test.AssertLog( "begin", "begin", "build", "save", "commit", "publish", "ship", "commit", "publish" );
    }

    [TestMethod]
    public async Task Composed_command_should_roll_back_both_when_inner_throws()
    {
        // the inner command captures the exception, so nothing throws through the outer transaction wrap
        using var test = new TestScope();
        test.On["save"] = _ => throw new InvalidOperationException( "save failed" );

        var result = await test.Get<ICheckoutCommand>().ExecuteAsync( new CreateOrder( "a" ) );

        Assert.IsInstanceOfType<InvalidOperationException>( result.Context.Exception );
        test.AssertLog( "begin", "begin", "build", "save", "rollback", "rollback" );
    }

    [TestMethod]
    public async Task Composed_command_should_roll_back_both_when_inner_throws_and_HaltOnError_is_false()
    {
        // the outer pipeline keeps running, but the failure is still recorded on the shared context
        using var test = new TestScope( haltOnError: false );
        test.On["save"] = _ => throw new InvalidOperationException( "save failed" );

        var result = await test.Get<ICheckoutCommand>().ExecuteAsync( new CreateOrder( "a" ) );

        Assert.IsTrue( result.Context.IsError );
        Assert.IsFalse( result.Context.IsCanceled );
        test.AssertLog( "begin", "begin", "build", "save", "rollback", "ship", "rollback" );
    }

    [TestMethod]
    public async Task Composed_command_should_roll_back_both_when_token_is_canceled_in_inner()
    {
        using var test = new TestScope();
        using var cts = new CancellationTokenSource();
        test.On["save"] = _ => cts.Cancel();

        var result = await test.Get<ICheckoutCommand>().ExecuteAsync( new CreateOrder( "a" ), cts.Token );

        Assert.IsTrue( result.Context.IsCanceled );
        test.AssertLog( "begin", "begin", "build", "save", "rollback", "rollback" );
    }

    [TestMethod]
    public async Task Composed_command_should_keep_inner_commit_when_outer_throws_later()
    {
        // known limitation: the inner transaction is independent unless the data layer joins the open one
        using var test = new TestScope();
        test.On["ship"] = _ => throw new InvalidOperationException( "ship failed" );

        var result = await test.Get<ICheckoutCommand>().ExecuteAsync( new CreateOrder( "a" ) );

        Assert.IsTrue( result.Context.IsError );
        test.AssertLog( "begin", "begin", "build", "save", "commit", "publish", "ship", "rollback" );
    }

    // Test scope

    private sealed class TestScope : IDisposable
    {
        private readonly ServiceProvider _root;
        private readonly IServiceScope _scope;
        private readonly Recorder _recorder = new();

        public TestScope( bool haltOnError = true )
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddSingleton( _recorder );
            services.AddSingleton<IPipelineContextFactory>( new TestContextFactory( haltOnError ) );
            services.AddScoped<UnitOfWork>();
            services.AddScoped<EventProfile>();
            services.AddScoped<TransactionProfile>();
            services.AddScoped<IWritePipelineFactory, WritePipelineFactory>();
            services.AddTransient<ICreateOrderCommand, CreateOrderCommand>();
            services.AddTransient<ICancelOrderCommand, CancelOrderCommand>();
            services.AddTransient<ICheckoutCommand, CheckoutCommand>();

            _root = services.BuildServiceProvider( new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true } );
            _scope = _root.CreateScope();
        }

        // behavior to run at a named point
        public Dictionary<string, Action<IPipelineContext>> On => _recorder.On;

        public T Get<T>() => _scope.ServiceProvider.GetRequiredService<T>();

        public void AssertLog( params string[] expected ) =>
            Assert.AreEqual( string.Join( ", ", expected ), string.Join( ", ", _recorder.Log ) );

        public void Dispose()
        {
            _scope.Dispose();
            _root.Dispose();
        }
    }

    private class Recorder
    {
        public List<string> Log { get; } = [];
        public Dictionary<string, Action<IPipelineContext>> On { get; } = [];

        public void Step( string name, IPipelineContext context )
        {
            Log.Add( name );
            Raise( name, context );
        }

        public void Raise( string name, IPipelineContext context = null )
        {
            if ( On.TryGetValue( name, out var action ) )
                action( context );
        }
    }

    // avoids the shared PipelineContextFactory.Instance, which other tests reset
    private class TestContextFactory( bool haltOnError ) : IPipelineContextFactory
    {
        public IPipelineContext Create( ILogger logger, CancellationToken cancellation = default ) =>
            new PipelineContext( cancellation ) { Logger = logger, HaltOnError = haltOnError };
    }

    // Profiles

    private class UnitOfWork( Recorder recorder )
    {
        public Task<Transaction> BeginAsync( CancellationToken cancellation )
        {
            cancellation.ThrowIfCancellationRequested();
            recorder.Log.Add( "begin" );
            return Task.FromResult( new Transaction( recorder ) );
        }
    }

    private class Transaction( Recorder recorder ) : IAsyncDisposable
    {
        private bool _committed;

        public Task CommitAsync( CancellationToken cancellation )
        {
            recorder.Raise( "committing" );
            cancellation.ThrowIfCancellationRequested();
            recorder.Log.Add( "commit" );
            _committed = true;
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync()
        {
            if ( !_committed )
                recorder.Log.Add( "rollback" );

            return default;
        }
    }

    // the transaction middleware from docs/site/middleware.md
    private class TransactionProfile( UnitOfWork unitOfWork ) : PipelineProfile
    {
        public override IPipelineBuilder<TStart, TOutput> OnBuild<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder ) =>
            builder.WrapAsync( async ( context, argument, next ) =>
            {
                await using var transaction = await unitOfWork.BeginAsync( context.CancellationToken );

                var result = await next( context, argument );

                if ( context.Success )
                    await transaction.CommitAsync( context.CancellationToken );

                return result;
            } );
    }

    private class EventProfile( Recorder recorder ) : PipelineProfile
    {
        public override IPipelineBuilder<TStart, TOutput> OnBuild<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder ) =>
            builder.WrapAsync( async ( context, argument, next ) =>
            {
                var result = await next( context, argument );

                if ( context.Success )
                    recorder.Log.Add( "publish" );

                return result;
            } );
    }

    private interface IWritePipelineFactory : IPipelineFactory;

    private class WritePipelineFactory( EventProfile events, TransactionProfile transaction )
        : ComposedPipelineFactory( events, transaction ), IWritePipelineFactory;

    // Commands

    private record CreateOrder( string Name );

    private record Order( string Name );

    private interface ICreateOrderCommand : ICommandFunction<CreateOrder, Order>;

    private class CreateOrderCommand(
        Recorder recorder,
        IWritePipelineFactory pipelines,
        IPipelineContextFactory contextFactory,
        ILogger<CreateOrderCommand> logger
    ) : CommandFunction<CreateOrder, Order>( contextFactory, logger ), ICreateOrderCommand
    {
        protected override FunctionAsync<CreateOrder, Order> CreatePipeline() =>
            pipelines.Create<CreateOrder, Order>( builder => builder
                .Pipe( BuildOrder )
                .CallAsync( SaveOrderAsync )
            );

        private Order BuildOrder( IPipelineContext context, CreateOrder request )
        {
            recorder.Step( "build", context );
            return new Order( request.Name );
        }

        private async Task SaveOrderAsync( IPipelineContext context, Order order )
        {
            await Task.Yield();
            recorder.Step( "save", context );
        }
    }

    private interface ICancelOrderCommand : ICommandProcedure<string>;

    private class CancelOrderCommand(
        Recorder recorder,
        IWritePipelineFactory pipelines,
        IPipelineContextFactory contextFactory,
        ILogger<CancelOrderCommand> logger
    ) : CommandProcedure<string>( contextFactory, logger ), ICancelOrderCommand
    {
        protected override ProcedureAsync<string> CreatePipeline() =>
            pipelines.CreateProcedure<string, string>( builder => builder
                .CallAsync( DeleteOrderAsync )
            );

        private async Task DeleteOrderAsync( IPipelineContext context, string name )
        {
            await Task.Yield();
            recorder.Step( "delete", context );
        }
    }

    private interface ICheckoutCommand : ICommandFunction<CreateOrder, Order>;

    private class CheckoutCommand(
        Recorder recorder,
        ICreateOrderCommand createOrder,
        IWritePipelineFactory pipelines,
        IPipelineContextFactory contextFactory,
        ILogger<CheckoutCommand> logger
    ) : CommandFunction<CreateOrder, Order>( contextFactory, logger ), ICheckoutCommand
    {
        protected override FunctionAsync<CreateOrder, Order> CreatePipeline() =>
            pipelines.Create<CreateOrder, Order>( builder => builder
                .PipeAsync( createOrder )
                .Call( ( context, _ ) => recorder.Step( "ship", context ) )
            );
    }
}
