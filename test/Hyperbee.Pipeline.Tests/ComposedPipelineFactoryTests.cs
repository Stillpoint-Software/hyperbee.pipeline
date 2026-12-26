using System.Threading.Tasks;
using Hyperbee.Pipeline.Context;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Hyperbee.Pipeline.Tests;

// How the factory composes profiles. The profiles here only mark where they run; see ComposedPipelineImportTests
// and ComposedPipelineCommandTests for example profiles.

[TestClass]
public class ComposedPipelineFactoryTests
{
    [TestMethod]
    public async Task Create_should_nest_profiles_with_last_outermost()
    {
        var factory = new TestFactory( new MarkProfile( "a" ), new MarkProfile( "b" ) );

        var command = factory.Create<string, string>( builder => builder
            .Pipe( ( ctx, arg ) => arg + "1" )
            .Pipe( ( ctx, arg ) => arg + "2" )
        );

        var result = await command( new PipelineContext(), "" );

        // wraps <> surround the pipeline; hooks () surround each step
        Assert.AreEqual( "<b<a(b(a1a)b)(b(a2a)b)a>b>", result );
    }

    [TestMethod]
    public async Task Create_should_nest_the_same_way_as_one_profile_or_chained_calls()
    {
        MarkProfile a = new( "a" ), b = new( "b" );

        var separate = new TestFactory( a, b ).Create<string, string>( Configure );
        var combined = new TestFactory( new BothProfile( a, b ) ).Create<string, string>( Configure );
        var chained = b.OnBuild( a.OnBuild( Configure( b.OnStart( a.OnStart( PipelineFactory.Start<string>() ) ) ) ) ).Build();

        var expected = await chained( new PipelineContext(), "" );

        Assert.AreEqual( expected, await separate( new PipelineContext(), "" ) );
        Assert.AreEqual( expected, await combined( new PipelineContext(), "" ) );

        static IPipelineBuilder<string, string> Configure( IPipelineStartBuilder<string, string> builder ) =>
            builder.Pipe( ( ctx, arg ) => arg + "1" );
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
    [DataRow( false, "b(a(step)a)b" )]
    [DataRow( true, "b(a()a)b" )]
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

    [TestMethod]
    [DataRow( "OnStart" )]
    [DataRow( "OnBuild" )]
    [DataRow( "OnAuthorize" )]
    public void Create_should_name_the_profile_that_returns_null( string method )
    {
        // the null profile is not last, so the next profile must not be the one that fails
        var factory = new TestFactory( new NullProfile( method ), new MarkProfile( "a" ) );

        var exception = Assert.ThrowsExactly<InvalidOperationException>( () =>
            factory.Create<string, string>( builder => builder.Pipe( ( ctx, arg ) => arg ) ) );

        StringAssert.Contains( exception.Message, nameof( NullProfile ) );
        StringAssert.Contains( exception.Message, method );
    }

    [TestMethod]
    public void Create_should_throw_when_configure_returns_null()
    {
        var factory = new TestFactory( new MarkProfile( "a" ) );

        var exception = Assert.ThrowsExactly<InvalidOperationException>( () => factory.Create<string, string>( _ => null ) );

        StringAssert.Contains( exception.Message, "configure" );
    }

    // Registration

    [TestMethod]
    [DataRow( ServiceLifetime.Transient )]
    [DataRow( ServiceLifetime.Scoped )]
    [DataRow( ServiceLifetime.Singleton )]
    public void AddPipelineProfile_and_factory_should_register_with_lifetime( ServiceLifetime lifetime )
    {
        var services = new ServiceCollection()
            .AddPipelineProfile<SkipProfile>( lifetime )
            .AddPipelineFactory<IRegisteredFactory, RegisteredFactory>( lifetime );

        Assert.IsTrue( services.All( x => x.Lifetime == lifetime ) );

        using var provider = services.BuildServiceProvider( new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true } );
        using var scope = provider.CreateScope();

        Assert.IsInstanceOfType<RegisteredFactory>( scope.ServiceProvider.GetRequiredService<IRegisteredFactory>() );
    }

    [TestMethod]
    public void AddPipelineProfile_and_factory_should_default_to_transient()
    {
        var services = new ServiceCollection()
            .AddPipelineProfile<SkipProfile>()
            .AddPipelineFactory<IRegisteredFactory, RegisteredFactory>();

        Assert.IsTrue( services.All( x => x.Lifetime == ServiceLifetime.Transient ) );
    }

    [TestMethod]
    public void AddPipelineProfile_should_replace_an_earlier_registration()
    {
        using var provider = new ServiceCollection()
            .AddPipelineProfile<SkipProfile>()
            .AddPipelineProfile<SkipProfile, DerivedSkipProfile>()
            .BuildServiceProvider();

        Assert.IsInstanceOfType<DerivedSkipProfile>( provider.GetRequiredService<SkipProfile>() );
    }

    // Test types

    private class TestFactory( params PipelineProfile[] profiles ) : ComposedPipelineFactory( profiles );

    private interface IRegisteredFactory : IComposedPipelineFactory;

    private class RegisteredFactory( SkipProfile skip ) : ComposedPipelineFactory( skip ), IRegisteredFactory;

    private class BothProfile( PipelineProfile first, PipelineProfile second ) : PipelineProfile
    {
        public override IPipelineStartBuilder<TStart, TStart> OnStart<TStart>( IPipelineStartBuilder<TStart, TStart> builder ) =>
            second.OnStart( first.OnStart( builder ) );

        public override IPipelineBuilder<TStart, TOutput> OnBuild<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder ) =>
            second.OnBuild( first.OnBuild( builder ) );
    }

    private class NullProfile( string method ) : PipelineProfile
    {
        public override IPipelineStartBuilder<TStart, TStart> OnStart<TStart>( IPipelineStartBuilder<TStart, TStart> builder ) =>
            method == nameof( OnStart ) ? null : builder;

        public override IPipelineBuilder<TStart, TOutput> OnBuild<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder ) =>
            method == nameof( OnBuild ) ? null : builder;

        public override IPipelineBuilder<TStart, TOutput> OnAuthorize<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder ) =>
            method == nameof( OnAuthorize ) ? null : builder;
    }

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

    private class DerivedSkipProfile : SkipProfile;
}
