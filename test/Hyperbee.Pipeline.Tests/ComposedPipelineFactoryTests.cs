using System.Threading.Tasks;
using Hyperbee.Pipeline.Context;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Hyperbee.Pipeline.Tests;

// How the factory composes profiles. See ComposedPipelineCommandTests for use in commands.

[TestClass]
public class ComposedPipelineFactoryTests
{
    [TestMethod]
    public async Task Create_should_nest_profiles_with_first_outermost()
    {
        var factory = new TestFactory( new MarkProfile( "a" ), new MarkProfile( "b" ) );

        var command = factory.Create<string, string>( builder => builder
            .Pipe( ( ctx, arg ) => arg + "1" )
            .Pipe( ( ctx, arg ) => arg + "2" )
        );

        var result = await command( new PipelineContext(), "" );

        // wraps <> surround the pipeline; hooks () surround each step
        Assert.AreEqual( "<a<b(a(b1b)a)(a(b2b)a)b>a>", result );
    }

    [TestMethod]
    public async Task Create_should_return_default_when_profile_skips_the_pipeline()
    {
        var ran = false;
        var command = new TestFactory( new SkipProfile() ).Create<string, int>( builder => builder
            .Pipe( ( ctx, arg ) => { ran = true; return 5; } )
        );

        var context = new PipelineContext();
        var result = await command( context, "" );

        Assert.IsFalse( ran );
        Assert.AreEqual( 0, result );
        Assert.IsNull( context.Exception );
    }

    [TestMethod]
    [DataRow( false, "a(b(step)b)a" )]
    [DataRow( true, "a(b()b)a" )]
    public async Task CreateProcedure_should_apply_profiles( bool cancel, string expected )
    {
        var log = "";
        var command = new TestFactory( new LogProfile( "a", Log ), new LogProfile( "b", Log ) )
            .CreateProcedure<string, string>( builder => builder
                .Call( ( ctx, arg ) => { if ( cancel ) ctx.CancelAfter(); } )
                .Call( ( ctx, arg ) => Log( arg ) )
            );

        var context = new PipelineContext();
        await command( context, "step" );

        Assert.AreEqual( cancel, context.IsCanceled );
        Assert.AreEqual( expected, log );

        void Log( string text ) => log += text;
    }

    [TestMethod]
    public void Create_should_throw_when_configure_is_null()
    {
        Assert.ThrowsExactly<ArgumentNullException>( () => new TestFactory().Create<string, string>( null ) );
        Assert.ThrowsExactly<ArgumentNullException>( () => new TestFactory().CreateProcedure<string, string>( null ) );
    }

    [TestMethod]
    public void Constructor_should_throw_when_profile_is_null()
    {
        Assert.ThrowsExactly<ArgumentException>( () => new TestFactory( new MarkProfile( "a" ), null ) );
    }

    // Test types

    private class TestFactory( params PipelineProfile[] profiles ) : ComposedPipelineFactory( profiles );

    private class MarkProfile( string name ) : PipelineProfile
    {
        public override IPipelineStartBuilder<TStart, TStart> OnStart<TStart>( IPipelineStartBuilder<TStart, TStart> builder ) =>
            builder.HookAsync( Surround<object, object>( $"({name}", $"{name})" ) );

        public override IPipelineBuilder<TStart, TOutput> OnBuild<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder ) =>
            builder.WrapAsync( Surround<TStart, TOutput>( $"<{name}", $"{name}>" ) );

        private static MiddlewareAsync<TStart, TOutput> Surround<TStart, TOutput>( string before, string after ) =>
            async ( context, argument, next ) =>
            {
                var result = await next( context, (TStart) (object) $"{argument}{before}" );
                return (TOutput) (object) $"{result}{after}";
            };
    }

    private class LogProfile( string name, Action<string> log ) : PipelineProfile
    {
        public override IPipelineBuilder<TStart, TOutput> OnBuild<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder ) =>
            builder.WrapAsync( async ( context, argument, next ) =>
            {
                log( $"{name}(" );
                var result = await next( context, argument );
                log( $"){name}" );
                return result;
            } );
    }

    private class SkipProfile : PipelineProfile
    {
        public override IPipelineBuilder<TStart, TOutput> OnBuild<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder ) =>
            builder.WrapAsync( ( context, argument, next ) => Task.FromResult<TOutput>( default ) );
    }
}
