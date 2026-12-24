using System.Threading.Tasks;
using Hyperbee.Pipeline.Commands;
using Hyperbee.Pipeline.Context;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Hyperbee.Pipeline.Tests;

// An example of the tests to write for your own profiles. The library does not include any profiles; the logging,
// transaction and events profiles below are samples that record what they do.
//
// One command, written with and without profiles, with a transaction inside events. Both forms must behave the
// same: the order is committed, and its event published, only when the whole pipeline succeeds.
//
// Tests compare the ordered log of what ran. "log" is the logging hook, which runs before each step.

[TestClass]
public class ComposedPipelineCommandTests
{
    private const bool WithProfiles = true;
    private const bool WithoutProfiles = false;

    // One command, both forms

    [TestMethod]
    [DataRow( WithProfiles )]
    [DataRow( WithoutProfiles )]
    public async Task Command_should_commit_then_publish_when_successful( bool useProfiles )
    {
        using var test = new TestScope( useProfiles );

        var result = await test.Get<ICreateOrderCommand>().ExecuteAsync( new CreateOrder( "a" ) );

        Assert.IsTrue( result.Context.Success );
        Assert.AreEqual( new Order( "a" ), result.Result );
        test.AssertLog( "begin, log, build, log, save, commit, publish" );
    }

    [TestMethod]
    [DataRow( WithProfiles, "build", "begin, log, build, rollback" )]
    [DataRow( WithoutProfiles, "build", "begin, log, build, rollback" )]
    [DataRow( WithProfiles, "save", "begin, log, build, log, save, rollback" )]
    [DataRow( WithoutProfiles, "save", "begin, log, build, log, save, rollback" )]
    [DataRow( WithProfiles, "commit", "begin, log, build, log, save, commit, rollback" )]
    [DataRow( WithoutProfiles, "commit", "begin, log, build, log, save, commit, rollback" )]
    public async Task Command_should_roll_back_and_not_publish_when_error( bool useProfiles, string failAt, string expected )
    {
        using var test = new TestScope( useProfiles );
        test.On[failAt] = _ => throw new InvalidOperationException( failAt );

        var result = await test.Get<ICreateOrderCommand>().ExecuteAsync( new CreateOrder( "a" ) );

        Assert.IsFalse( result.Context.Success );
        Assert.IsInstanceOfType<InvalidOperationException>( result.Context.Exception );
        Assert.IsNull( result.Result );
        test.AssertLog( expected );
    }

    [TestMethod]
    [DataRow( WithProfiles )]
    [DataRow( WithoutProfiles )]
    public async Task Command_should_report_error_but_keep_commit_when_publish_throws( bool useProfiles )
    {
        // events are published after the transaction has committed
        using var test = new TestScope( useProfiles );
        test.On["publish"] = _ => throw new InvalidOperationException( "publish" );

        var result = await test.Get<ICreateOrderCommand>().ExecuteAsync( new CreateOrder( "a" ) );

        Assert.IsFalse( result.Context.Success );
        Assert.IsInstanceOfType<InvalidOperationException>( result.Context.Exception );
        test.AssertLog( "begin, log, build, log, save, commit, publish" );
    }

    // Canceling during "save", the last step, matters most: the step returns normally, so nothing throws
    // through the transaction and only its context.Success check prevents the commit.

    [TestMethod]
    [DataRow( WithProfiles, "build", "begin, log, build, rollback" )]
    [DataRow( WithoutProfiles, "build", "begin, log, build, rollback" )]
    [DataRow( WithProfiles, "save", "begin, log, build, log, save, rollback" )]
    [DataRow( WithoutProfiles, "save", "begin, log, build, log, save, rollback" )]
    [DataRow( WithProfiles, "commit", "begin, log, build, log, save, commit, rollback" )]
    [DataRow( WithoutProfiles, "commit", "begin, log, build, log, save, commit, rollback" )]
    public async Task Command_should_roll_back_and_not_publish_when_token_is_canceled( bool useProfiles, string cancelAt, string expected )
    {
        using var test = new TestScope( useProfiles );
        using var cts = new CancellationTokenSource();
        test.On[cancelAt] = _ => cts.Cancel();

        var result = await test.Get<ICreateOrderCommand>().ExecuteAsync( new CreateOrder( "a" ), cts.Token );

        Assert.IsFalse( result.Context.Success );
        Assert.IsTrue( result.Context.IsCanceled );
        test.AssertLog( expected );
    }

    [TestMethod]
    [DataRow( WithProfiles )]
    [DataRow( WithoutProfiles )]
    public async Task Command_should_not_begin_transaction_when_token_is_already_canceled( bool useProfiles )
    {
        using var test = new TestScope( useProfiles );
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var result = await test.Get<ICreateOrderCommand>().ExecuteAsync( new CreateOrder( "a" ), cts.Token );

        Assert.IsFalse( result.Context.Success );
        Assert.IsTrue( result.Context.IsCanceled );
        test.AssertLog( "" );
    }

    [TestMethod]
    [DataRow( WithProfiles )]
    [DataRow( WithoutProfiles )]
    public async Task Command_should_return_value_but_roll_back_when_step_cancels_with_value( bool useProfiles )
    {
        using var test = new TestScope( useProfiles );
        test.On["save"] = context => context.CancelAfter( new Order( "existing" ) );

        var result = await test.Get<ICreateOrderCommand>().ExecuteAsync( new CreateOrder( "a" ) );

        Assert.IsFalse( result.Context.Success );
        Assert.IsTrue( result.Context.IsCanceled );
        Assert.AreEqual( new Order( "existing" ), result.Result );
        test.AssertLog( "begin, log, build, log, save, rollback" );
    }

    // Substituting a profile changes the middleware without changing the command or the factory

    [TestMethod]
    public async Task Command_should_use_substituted_profile()
    {
        using var test = new TestScope( configure: services => services.AddPipelineProfile<EventsProfile, NoEventsProfile>() );

        var result = await test.Get<ICreateOrderCommand>().ExecuteAsync( new CreateOrder( "a" ) );

        Assert.IsTrue( result.Context.Success );
        test.AssertLog( "begin, log, build, log, save, commit" );
    }

    // A command that composes another command: each applies its own profiles

    [TestMethod]
    public async Task Composed_command_should_commit_and_publish_for_each_command_when_successful()
    {
        using var test = new TestScope();

        var result = await test.Get<ICheckoutCommand>().ExecuteAsync( new CreateOrder( "a" ) );

        Assert.IsTrue( result.Context.Success );
        test.AssertLog( "begin, log, begin, log, build, log, save, commit, publish, log, ship, commit, publish" );
    }

    [TestMethod]
    [DataRow( true, "begin, log, begin, log, build, log, save, rollback, rollback" )]
    [DataRow( false, "begin, log, begin, log, build, log, save, rollback, log, ship, rollback" )]
    public async Task Composed_command_should_roll_back_both_when_inner_throws( bool haltOnError, string expected )
    {
        // the inner command records the exception on the shared context instead of throwing to the outer one
        using var test = new TestScope( haltOnError: haltOnError );
        test.On["save"] = _ => throw new InvalidOperationException( "save" );

        var result = await test.Get<ICheckoutCommand>().ExecuteAsync( new CreateOrder( "a" ) );

        Assert.IsFalse( result.Context.Success );
        Assert.IsInstanceOfType<InvalidOperationException>( result.Context.Exception );
        test.AssertLog( expected );
    }

    [TestMethod]
    public async Task Composed_command_should_roll_back_both_when_token_is_canceled_in_inner()
    {
        using var test = new TestScope();
        using var cts = new CancellationTokenSource();
        test.On["save"] = _ => cts.Cancel();

        var result = await test.Get<ICheckoutCommand>().ExecuteAsync( new CreateOrder( "a" ), cts.Token );

        Assert.IsFalse( result.Context.Success );
        Assert.IsTrue( result.Context.IsCanceled );
        test.AssertLog( "begin, log, begin, log, build, log, save, rollback, rollback" );
    }

    [TestMethod]
    public async Task Composed_command_should_keep_inner_commit_when_outer_throws_later()
    {
        // documented limitation: the inner transaction is independent unless the data layer joins the open one
        using var test = new TestScope();
        test.On["ship"] = _ => throw new InvalidOperationException( "ship" );

        var result = await test.Get<ICheckoutCommand>().ExecuteAsync( new CreateOrder( "a" ) );

        Assert.IsFalse( result.Context.Success );
        test.AssertLog( "begin, log, begin, log, build, log, save, commit, publish, log, ship, rollback" );
    }

    // Commands

    public record CreateOrder( string Name );

    public record Order( string Name );

    public interface ICreateOrderCommand : ICommandFunction<CreateOrder, Order>;

    private class CreateOrderSteps( Recorder recorder )
    {
        public Order BuildOrder( IPipelineContext context, CreateOrder request )
        {
            recorder.Record( "build", context );
            return new Order( request.Name );
        }

        public async Task SaveOrderAsync( IPipelineContext context, Order order )
        {
            await Task.Yield();
            recorder.Record( "save", context );
        }
    }

    private class CreateOrderCommand(
        CreateOrderSteps steps,
        IWritePipelineFactory pipelines,
        IPipelineContextFactory contextFactory,
        ILogger<CreateOrderCommand> logger
    ) : CommandFunction<CreateOrder, Order>( contextFactory, logger ), ICreateOrderCommand
    {
        protected override FunctionAsync<CreateOrder, Order> CreatePipeline() =>
            pipelines.Create<CreateOrder, Order>( builder => builder
                .Pipe( steps.BuildOrder )
                .CallAsync( steps.SaveOrderAsync )
            );
    }

    private class CreateOrderWithoutProfilesCommand(
        CreateOrderSteps steps,
        Recorder recorder,
        IPipelineContextFactory contextFactory,
        ILogger<CreateOrderWithoutProfilesCommand> logger
    ) : CommandFunction<CreateOrder, Order>( contextFactory, logger ), ICreateOrderCommand
    {
        protected override FunctionAsync<CreateOrder, Order> CreatePipeline() =>
            PipelineFactory
                .Start<CreateOrder>()
                .WithTestLogging( recorder )
                .Pipe( steps.BuildOrder )
                .CallAsync( steps.SaveOrderAsync )
                .WithTestTransaction( recorder )
                .WithTestEvents( recorder )
                .Build();
    }

    public interface ICheckoutCommand : ICommandFunction<CreateOrder, Order>;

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
                .Call( ( context, _ ) => recorder.Record( "ship", context ) )
            );
    }

    // Sample profiles and factory

    private class LoggingProfile( Recorder recorder ) : PipelineProfile
    {
        public override IPipelineStartBuilder<TStart, TStart> OnStart<TStart>( IPipelineStartBuilder<TStart, TStart> builder ) =>
            builder.WithTestLogging( recorder );
    }

    private class EventsProfile( Recorder recorder ) : PipelineProfile
    {
        public override IPipelineBuilder<TStart, TOutput> OnBuild<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder ) =>
            builder.WithTestEvents( recorder );
    }

    private class NoEventsProfile( Recorder recorder ) : EventsProfile( recorder )
    {
        public override IPipelineBuilder<TStart, TOutput> OnBuild<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder ) => builder;
    }

    private class TransactionProfile( Recorder recorder ) : PipelineProfile
    {
        public override IPipelineBuilder<TStart, TOutput> OnBuild<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder ) =>
            builder.WithTestTransaction( recorder );
    }

    private interface IWritePipelineFactory : IComposedPipelineFactory;

    // events is last, so it is outside the transaction and publishes after the commit
    private class WritePipelineFactory( LoggingProfile logging, TransactionProfile transaction, EventsProfile events )
        : ComposedPipelineFactory( logging, transaction, events ), IWritePipelineFactory;

    // Test scope

    private sealed class TestScope : IDisposable
    {
        private readonly ServiceProvider _root;
        private readonly IServiceScope _scope;
        private readonly Recorder _recorder = new();

        public TestScope( bool useProfiles = true, bool haltOnError = true, Action<IServiceCollection> configure = null )
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddSingleton<IPipelineContextFactory>( new TestContextFactory( haltOnError ) );
            services.AddScoped( _ => _recorder );
            services.AddPipelineProfile<LoggingProfile>();
            services.AddPipelineProfile<TransactionProfile>();
            services.AddPipelineProfile<EventsProfile>();
            services.AddPipelineFactory<IWritePipelineFactory, WritePipelineFactory>();
            services.AddTransient<CreateOrderSteps>();
            services.AddTransient<ICheckoutCommand, CheckoutCommand>();

            if ( useProfiles )
                services.AddTransient<ICreateOrderCommand, CreateOrderCommand>();
            else
                services.AddTransient<ICreateOrderCommand, CreateOrderWithoutProfilesCommand>();

            configure?.Invoke( services );

            _root = services.BuildServiceProvider( new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true } );
            _scope = _root.CreateScope();
        }

        // behavior to run at a named point
        public Dictionary<string, Action<IPipelineContext>> On => _recorder.On;

        public T Get<T>() => _scope.ServiceProvider.GetRequiredService<T>();

        public void AssertLog( string expected ) => Assert.AreEqual( expected, string.Join( ", ", _recorder.Log ) );

        public void Dispose()
        {
            _scope.Dispose();
            _root.Dispose();
        }
    }

    // avoids the shared PipelineContextFactory.Instance, which other tests reset
    private class TestContextFactory( bool haltOnError ) : IPipelineContextFactory
    {
        public IPipelineContext Create( ILogger logger, CancellationToken cancellation = default ) =>
            new PipelineContext( cancellation ) { Logger = logger, HaltOnError = haltOnError };
    }
}

// Records what ran, and runs any behavior the test attached to that point

internal class Recorder
{
    public List<string> Log { get; } = [];
    public Dictionary<string, Action<IPipelineContext>> On { get; } = [];

    public void Record( string name, IPipelineContext context )
    {
        Log.Add( name );

        if ( On.TryGetValue( name, out var action ) )
            action( context );
    }
}

// Middleware like that in docs/site/pipeline-profiles.md, writing to a recorder in place of real services

internal static class RecorderMiddleware
{
    public static IPipelineStartBuilder<TStart, TOutput> WithTestLogging<TStart, TOutput>(
        this IPipelineStartBuilder<TStart, TOutput> builder, Recorder recorder )
    {
        return builder.HookAsync( async ( context, argument, next ) =>
        {
            recorder.Record( "log", context );
            return await next( context, argument );
        } );
    }

    public static IPipelineBuilder<TStart, TOutput> WithTestEvents<TStart, TOutput>(
        this IPipelineBuilder<TStart, TOutput> builder, Recorder recorder )
    {
        return builder.WrapAsync( async ( context, argument, next ) =>
        {
            var result = await next( context, argument );

            if ( context.Success )
                recorder.Record( "publish", context );

            return result;
        } );
    }

    public static IPipelineBuilder<TStart, TOutput> WithTestTransaction<TStart, TOutput>(
        this IPipelineBuilder<TStart, TOutput> builder, Recorder recorder )
    {
        return builder.WrapAsync( async ( context, argument, next ) =>
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            await using var transaction = new Transaction( recorder, context );

            var result = await next( context, argument );

            if ( context.Success )
                transaction.Commit();

            return result;
        } );
    }

    // rolls back on dispose unless committed
    private class Transaction : IAsyncDisposable
    {
        private readonly Recorder _recorder;
        private readonly IPipelineContext _context;
        private bool _committed;

        public Transaction( Recorder recorder, IPipelineContext context )
        {
            _recorder = recorder;
            _context = context;
            _recorder.Record( "begin", _context );
        }

        public void Commit()
        {
            _recorder.Record( "commit", _context ); // the attempt, which can fail or be canceled
            _context.CancellationToken.ThrowIfCancellationRequested();
            _committed = true;
        }

        public ValueTask DisposeAsync()
        {
            if ( !_committed )
                _recorder.Record( "rollback", _context );

            return default;
        }
    }
}
