using System.Net.Http;
using System.Threading.Tasks;
using Hyperbee.Pipeline.Commands;
using Hyperbee.Pipeline.Context;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Hyperbee.Pipeline.Tests;

// The example from docs/site/pipeline-profiles.md: a command that fetches with retries, a command that saves
// in a transaction, and a command that composes both. Each uses a different factory.

[TestClass]
public class ComposedPipelineImportTests
{
    [TestMethod]
    [DataRow( 0, "[ [ get ] [ begin insert commit ] ]" )]
    [DataRow( 2, "[ [ get get get ] [ begin insert commit ] ]" )]
    public async Task Import_should_fetch_then_save_when_fetch_succeeds_within_retries( int failures, string expected )
    {
        using var test = new TestScope();
        test.Get = attempt => attempt > failures ? new Rate( 1.5m ) : throw new HttpRequestException();

        var result = await test.Resolve<ImportRateCommand>().ExecuteAsync( "USD" );

        Assert.IsTrue( result.Context.Success );
        Assert.AreEqual( new SavedRate( 1.5m ), result.Result );
        Assert.AreEqual( expected, test.Log );
    }

    [TestMethod]
    public async Task Import_should_not_begin_transaction_when_every_fetch_fails()
    {
        using var test = new TestScope();
        test.Get = _ => throw new HttpRequestException();

        var result = await test.Resolve<ImportRateCommand>().ExecuteAsync( "USD" );

        Assert.IsInstanceOfType<HttpRequestException>( result.Context.Exception );
        Assert.IsNull( result.Result );
        Assert.AreEqual( "[ [ get get get ] ]", test.Log );
    }

    [TestMethod]
    public async Task Import_should_not_retry_or_begin_transaction_when_canceled_during_fetch()
    {
        using var test = new TestScope();
        using var cts = new CancellationTokenSource();
        test.Get = _ =>
        {
            cts.Cancel();
            throw new HttpRequestException();
        };

        var result = await test.Resolve<ImportRateCommand>().ExecuteAsync( "USD", cts.Token );

        Assert.IsTrue( result.Context.IsCanceled );
        Assert.IsNull( result.Result );
        Assert.AreEqual( "[ [ get ] ]", test.Log );
    }

    [TestMethod]
    public async Task Import_should_roll_back_when_insert_fails()
    {
        using var test = new TestScope();
        test.Insert = () => throw new InvalidOperationException();

        var result = await test.Resolve<ImportRateCommand>().ExecuteAsync( "USD" );

        Assert.IsInstanceOfType<InvalidOperationException>( result.Context.Exception );
        Assert.AreEqual( "[ [ get ] [ begin insert rollback ] ]", test.Log );
    }

    [TestMethod]
    public async Task Retry_should_not_run_around_a_composed_command()
    {
        // the composed command records its exception on the context, so the outer retry has nothing to catch
        using var test = new TestScope();
        test.Insert = () => throw new InvalidOperationException();

        var save = (ICommandFunction<Rate, SavedRate>) test.Resolve<SaveRateCommand>();
        var pipeline = test.Resolve<HttpPipelineFactory>().Create<Rate, SavedRate>( builder => builder.PipeAsync( save ) );

        var context = new PipelineContext();
        await pipeline( context, new Rate( 1.5m ) );

        Assert.IsInstanceOfType<InvalidOperationException>( context.Exception );
        Assert.AreEqual( "[ [ begin insert rollback ] ]", test.Log );
    }

    // Commands

    private record Rate( decimal Value );

    private record SavedRate( decimal Value );

    private class FetchRateCommand( TestScope test, HttpPipelineFactory pipelines, IPipelineContextFactory contextFactory, ILogger<FetchRateCommand> logger )
        : CommandFunction<string, Rate>( contextFactory, logger )
    {
        private int _attempts;

        protected override FunctionAsync<string, Rate> CreatePipeline() =>
            pipelines.Create<string, Rate>( builder => builder.PipeAsync( GetRateAsync ) );

        private async Task<Rate> GetRateAsync( IPipelineContext context, string currency )
        {
            await Task.Yield();
            test.Write( "get" );
            return test.Get( ++_attempts );
        }
    }

    private class SaveRateCommand( TestScope test, DatabasePipelineFactory pipelines, IPipelineContextFactory contextFactory, ILogger<SaveRateCommand> logger )
        : CommandFunction<Rate, SavedRate>( contextFactory, logger )
    {
        protected override FunctionAsync<Rate, SavedRate> CreatePipeline() =>
            pipelines.Create<Rate, SavedRate>( builder => builder.PipeAsync( InsertRateAsync ) );

        private async Task<SavedRate> InsertRateAsync( IPipelineContext context, Rate rate )
        {
            await Task.Yield();
            test.Write( "insert" );
            test.Insert();
            return new SavedRate( rate.Value );
        }
    }

    private class ImportRateCommand(
        FetchRateCommand fetchRate,
        SaveRateCommand saveRate,
        DefaultPipelineFactory pipelines,
        IPipelineContextFactory contextFactory,
        ILogger<ImportRateCommand> logger
    ) : CommandFunction<string, SavedRate>( contextFactory, logger )
    {
        protected override FunctionAsync<string, SavedRate> CreatePipeline() =>
            pipelines.Create<string, SavedRate>( builder => builder.PipeAsync( fetchRate ).PipeAsync( saveRate ) );
    }

    // Profiles and factories

    private class DefaultProfile( TestScope test ) : PipelineProfile
    {
        public override IPipelineBuilder<TStart, TOutput> OnBuild<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder ) =>
            builder.WrapAsync( async ( context, argument, next ) =>
            {
                test.Write( "[" );

                try
                {
                    return await next( context, argument );
                }
                finally
                {
                    test.Write( "]" );
                }
            } );
    }

    private class HttpProfile : PipelineProfile
    {
        // the retry from docs/site/advanced-patterns.md
        public override IPipelineBuilder<TStart, TOutput> OnBuild<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder ) =>
            builder.WrapAsync( async ( context, argument, next ) =>
            {
                var attempt = 0;

                while ( true )
                {
                    try { return await next( context, argument ); }
                    catch when ( ++attempt < 3 ) { }
                }
            } );
    }

    private class DatabaseProfile( TestScope test ) : PipelineProfile
    {
        public override IPipelineBuilder<TStart, TOutput> OnBuild<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder ) =>
            builder.WrapAsync( async ( context, argument, next ) =>
            {
                var committed = false;
                test.Write( "begin" );

                try
                {
                    var result = await next( context, argument );
                    committed = context.Success;
                    return result;
                }
                finally
                {
                    test.Write( committed ? "commit" : "rollback" );
                }
            } );
    }

    private class DefaultPipelineFactory( DefaultProfile common ) : ComposedPipelineFactory( common );

    private class HttpPipelineFactory( DefaultProfile common, HttpProfile http ) : ComposedPipelineFactory( common, http );

    private class DatabasePipelineFactory( DefaultProfile common, DatabaseProfile database ) : ComposedPipelineFactory( common, database );

    // Test scope

    private sealed class TestScope : IDisposable
    {
        private readonly List<string> _log = [];
        private readonly ServiceProvider _services;

        public Func<int, Rate> Get { get; set; } = _ => new Rate( 1.5m );
        public Action Insert { get; set; } = () => { };
        public string Log => string.Join( " ", _log );

        public TestScope()
        {
            _services = new ServiceCollection()
                .AddLogging()
                .AddSingleton( this )
                .AddSingleton<IPipelineContextFactory, TestContextFactory>()
                .AddTransient<DefaultProfile>()
                .AddTransient<HttpProfile>()
                .AddTransient<DatabaseProfile>()
                .AddTransient<DefaultPipelineFactory>()
                .AddTransient<HttpPipelineFactory>()
                .AddTransient<DatabasePipelineFactory>()
                .AddTransient<FetchRateCommand>()
                .AddTransient<SaveRateCommand>()
                .AddTransient<ImportRateCommand>()
                .BuildServiceProvider();
        }

        public T Resolve<T>() => _services.GetRequiredService<T>();

        public void Write( string text ) => _log.Add( text );

        public void Dispose() => _services.Dispose();
    }

    // avoids the shared PipelineContextFactory.Instance, which other tests reset
    private class TestContextFactory : IPipelineContextFactory
    {
        public IPipelineContext Create( ILogger logger, CancellationToken cancellation = default ) =>
            new PipelineContext( cancellation ) { Logger = logger };
    }
}
