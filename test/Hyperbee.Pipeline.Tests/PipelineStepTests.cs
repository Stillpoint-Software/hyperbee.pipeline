using System.Reflection;
using Hyperbee.Pipeline.Commands;
using Hyperbee.Pipeline.Context;
using Microsoft.Extensions.Logging.Abstractions;

namespace Hyperbee.Pipeline.Tests;

[TestClass]
public class PipelineStepTests
{
    // step names

    [TestMethod]
    public async Task Name_should_describe_the_step()
    {
        var names = new List<string>();
        Function<int, int> triple = ( _, arg ) => arg * 3;

        var pipeline = PipelineFactory
            .Start<int>()
            .HookAsync( Record( names ) )
            .Pipe( ( ctx, arg ) => arg + 1 )
            .Pipe( AddTwo )
            .Pipe( Local )
            .Pipe( triple )
            .Call( ( ctx, arg ) => { } )
            .Pipe( ( ctx, arg ) => arg, "named" )
            .Pipe( ( ctx, arg ) => arg, ctx => ctx.Name = "configured" )
            .CancelIf( ( ctx, arg ) => false )
            .Build();

        await pipeline( new PipelineContext(), 1 );

        CollectionAssert.AreEqual(
            new[] { "( ctx, arg ) => arg + 1", nameof( AddTwo ), nameof( Local ), nameof( triple ), "( ctx, arg ) => { }", "named", "configured", "CancelIf" },
            names );

        return;

        static int Local( IPipelineContext context, int argument ) => argument;
    }

    [TestMethod]
    public async Task Name_should_fit_on_one_line()
    {
        var names = new List<string>();

        var pipeline = PipelineFactory
            .Start<int>()
            .HookAsync( Record( names ) )
            .Pipe( ( ctx, arg ) =>
            {
                var first = arg + 1;
                var second = first + 1;
                return second * 2;
            } )
            .Build();

        await pipeline( new PipelineContext(), 1 );

        Assert.AreEqual( "( ctx, arg ) => { var first = arg + 1; var second = first...", names.Single() );
    }

    [TestMethod]
    public async Task Name_should_be_the_class_of_a_command()
    {
        var names = new List<string>();
        ICommandFunction<int, int> command = new FailingCommand();

        var pipeline = PipelineFactory
            .Start<int>()
            .HookAsync( Record( names ) )
            .PipeAsync( command )
            .PipeAsync( command, "named" )
            .Build();

        await pipeline( new PipelineContext { HaltOnError = false }, 1 );

        CollectionAssert.AreEqual( new[] { nameof( FailingCommand ), "named" }, names );
    }

    [TestMethod]
    public async Task Name_should_be_the_method_that_adds_a_wrap()
    {
        var names = new List<string>();

        var pipeline = WithNameWrap( PipelineFactory.Start<int>().Pipe( AddTwo ), names ).Build();
        await pipeline( new PipelineContext(), 1 );

        Assert.AreEqual( nameof( WithNameWrap ), names.Single() );
    }

    // failed step

    [TestMethod]
    public async Task FailedStep_should_be_null_without_an_error()
    {
        IPipelineContext context = new PipelineContext();

        await PipelineFactory.Start<int>().Pipe( AddTwo ).Build()( context, 1 );

        Assert.IsTrue( context.Success );
        Assert.IsNull( context.FailedStep );
    }

    [TestMethod]
    public async Task FailedStep_should_be_the_path_to_the_step_in_a_command()
    {
        IPipelineContext context = new PipelineContext();

        var pipeline = PipelineFactory
            .Start<int>()
            .Pipe( AddTwo )
            .PipeAsync( new FailingCommand() )
            .Pipe( AddTwo )
            .WrapAsync( ( ctx, arg, next ) => next( ctx, arg ), "import" )
            .Build();

        await pipeline( context, 1 );

        Assert.IsTrue( context.IsError );
        Assert.AreEqual( "import > FailingCommand > FailAsync", context.FailedStep );
        Assert.IsNull( context.Name );
    }

    [TestMethod]
    public async Task FailedStep_should_not_change_when_middleware_wraps_the_exception()
    {
        IPipelineContext context = new PipelineContext();

        var pipeline = PipelineFactory
            .Start<int>()
            .Pipe( Fail )
            .WrapAsync( async ( ctx, arg, next ) =>
            {
                try
                {
                    return await next( ctx, arg );
                }
                catch ( InvalidOperationException ex )
                {
                    throw new CommandException( "wrapped", ex );
                }
            }, "map" )
            .Build();

        await pipeline( context, 1 );

        Assert.IsInstanceOfType<CommandException>( context.Exception );
        Assert.AreEqual( "map > Fail", context.FailedStep );
    }

    [TestMethod]
    public async Task FailedStep_should_be_null_when_a_retry_succeeds()
    {
        IPipelineContext context = new PipelineContext();
        var attempts = 0;

        var pipeline = PipelineFactory
            .Start<int>()
            .Pipe( ( ctx, arg ) => ++attempts == 1 ? Fail( ctx, arg ) : arg )
            .WrapAsync( async ( ctx, arg, next ) =>
            {
                try
                {
                    return await next( ctx, arg );
                }
                catch ( InvalidOperationException )
                {
                    return await next( ctx, arg );
                }
            } )
            .Build();

        var result = await pipeline( context, 1 );

        Assert.AreEqual( 1, result );
        Assert.IsNull( context.FailedStep );
    }

    [TestMethod]
    public async Task FailedStep_should_be_the_last_failure_of_a_retry()
    {
        IPipelineContext context = new PipelineContext();
        var attempts = 0;

        var pipeline = PipelineFactory
            .Start<int>()
            .Pipe( ( ctx, arg ) => ++attempts == 1 ? Fail( ctx, arg ) : arg, "first" )
            .Pipe( Fail, "second" )
            .WrapAsync( async ( ctx, arg, next ) =>
            {
                try
                {
                    return await next( ctx, arg );
                }
                catch ( InvalidOperationException )
                {
                    return await next( ctx, arg );
                }
            }, "retry" )
            .Build();

        await pipeline( context, 1 );

        Assert.AreEqual( "retry > second", context.FailedStep );
    }

    [TestMethod]
    public async Task FailedStep_should_be_on_the_context_of_a_branch()
    {
        IPipelineContext context = new PipelineContext();
        IPipelineContext branch = null;

        var pipeline = PipelineFactory
            .Start<int>()
            .WaitAll( builders => builders.Create(
                    builder => builder.Pipe( AddTwo ),
                    builder => builder.PipeAsync( new FailingCommand() )
                ),
                ( ctx, arg, results ) =>
                {
                    branch = results[1].Context;
                    return arg;
                },
                ctx => ctx.Name = "load" )
            .Build();

        await pipeline( context, 1 );

        Assert.IsNull( context.FailedStep );
        Assert.AreEqual( "load > FailingCommand > FailAsync", branch.FailedStep );
    }

    [TestMethod]
    public async Task FailedStep_should_be_the_step_that_records_an_exception()
    {
        IPipelineContext context = new PipelineContext();

        var pipeline = PipelineFactory
            .Start<int>()
            .Call( ( ctx, arg ) => ctx.Exception = new InvalidOperationException(), "check" )
            .Build();

        await pipeline( context, 1 );

        Assert.AreEqual( "check", context.FailedStep );
    }

    // description

    [TestMethod]
    public void Describe_should_list_nested_steps()
    {
        ICommandFunction<int, int> command = new FailingCommand();

        var pipeline = PipelineFactory
            .Start<int>()
            .HookAsync( ( ctx, arg, next ) => next( ctx, arg ) )
            .Pipe( AddTwo, name: "add" )
            .PipeAsync( command )
            .Call( b => b.Call( ( ctx, arg ) => { }, "log" ) )
            .PipeIf( ( ctx, arg ) => arg > 0, b => b.Pipe( AddTwo, "more" ) )
            .WaitAll( builders => builders.Create( b => b.Pipe( AddTwo, "left" ), b => b.Pipe( AddTwo, "right" ) ) )
            .WrapAsync( ( ctx, arg, next ) => next( ctx, arg ), "import" )
            .Build();

        // the lines are those of this file, and only matter to someone who reads them
        var description = System.Text.RegularExpressions.Regex.Replace( pipeline.Describe(), @"PipelineStepTests\.cs:\d+", "file:line" );

        Assert.AreEqual( string.Join( '\n',
            "Wrap import",
            "  Hook Describe_should_list_nested_steps",
            "  Pipe add (file:line)",
            "  Pipe FailingCommand",
            "    Pipe FailAsync (file:line)",
            "  Call",
            "    Call log (file:line)",
            "  PipeIf",
            "    Pipe more (file:line)",
            "  WaitAll",
            "    Branch",
            "      Pipe left (file:line)",
            "    Branch",
            "      Pipe right (file:line)"
        ), description );
    }

    [TestMethod]
    public void GetSteps_should_work_for_procedures_and_composed_pipelines()
    {
        var inner = PipelineFactory.Start<int>().Pipe( AddTwo ).Build();
        var pipeline = PipelineFactory.Start<int>().PipeAsync( inner ).BuildAsProcedure();

        var step = pipeline.GetSteps().Single();

        Assert.AreEqual( nameof( inner ), step.Name );
        Assert.AreEqual( nameof( AddTwo ), step.Steps.Single().Name );
    }

    [TestMethod]
    public void GetSteps_should_be_empty_for_other_delegates()
    {
        FunctionAsync<int, int> function = ( _, arg ) => Task.FromResult( arg );

        Assert.IsEmpty( function.GetSteps() );
        Assert.AreEqual( string.Empty, function.Describe() );
    }

    // assemblies compiled against earlier versions bind to these signatures

    [TestMethod]
    [DataRow( typeof( PipeStatementBuilder ), "Pipe" )]
    [DataRow( typeof( PipeStatementBuilder ), "PipeAsync" )]
    [DataRow( typeof( CallStatementBuilder ), "Call" )]
    [DataRow( typeof( CallStatementBuilder ), "CallAsync" )]
    public void Overloads_without_caller_information_should_remain( Type type, string method )
    {
        var types = type
            .GetMethods( BindingFlags.Public | BindingFlags.Static )
            .Where( x => x.Name == method && x.GetParameters().Length == 3 )
            .Select( x => x.GetParameters()[2].ParameterType )
            .ToArray();

        CollectionAssert.AreEquivalent( new[] { typeof( string ), typeof( Action<IPipelineContext> ) }, types );
    }

    private static int AddTwo( IPipelineContext context, int argument ) => argument + 2;

    private static int Fail( IPipelineContext context, int argument ) => throw new InvalidOperationException( "failed" );

    private static IPipelineBuilder<int, int> WithNameWrap( IPipelineBuilder<int, int> builder, List<string> names )
    {
        return builder.WrapAsync( ( context, argument, next ) =>
        {
            names.Add( context.Name );
            return next( context, argument );
        } );
    }

    private static MiddlewareAsync<object, object> Record( List<string> names )
    {
        return ( context, argument, next ) =>
        {
            names.Add( context.Name );
            return next( context, argument );
        };
    }

    private class FailingCommand() : CommandFunction<int, int>( PipelineContextFactory.CreateFactory(), NullLogger.Instance )
    {
        protected override FunctionAsync<int, int> CreatePipeline() => PipelineFactory
            .Start<int>()
            .PipeAsync( FailAsync )
            .Build();

        private static async Task<int> FailAsync( IPipelineContext context, int argument )
        {
            await Task.Yield();
            throw new InvalidOperationException( "failed" );
        }
    }
}
