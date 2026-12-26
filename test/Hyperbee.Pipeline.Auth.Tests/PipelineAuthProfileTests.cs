using System.ComponentModel.Design;
using System.Security.Claims;
using Hyperbee.Pipeline.Auth.Tests.TestSupport;
using Hyperbee.Pipeline.Context;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Hyperbee.Pipeline.Auth.Tests;

[TestClass]
public class PipelineAuthProfileTests
{
    [TestMethod]
    public async Task WithAuth_should_load_the_principal_in_a_profile()
    {
        var command = new TestPipelineFactory( new AuthProfile() )
            .Create<string, string?>( builder => builder.Pipe( ( context, _ ) => LoadedPrincipal( context )?.FindFirst( "Role" )?.Value ) );

        var context = CreateContext();
        var result = await command( context, "input" );

        Assert.AreEqual( "reader", result );
        Assert.IsTrue( context.Success );

        // reads the stored item, because GetClaimsPrincipal would load it
        static ClaimsPrincipal? LoadedPrincipal( IPipelineContext context ) =>
            context.Items.TryGetValue<ClaimsPrincipal>( "ClaimsPrincipalKey", out var principal ) ? principal : null;
    }

    [TestMethod]
    [DataRow( "reader", true )]
    [DataRow( "writer", false )]
    public async Task WithAuth_should_validate_claims_in_a_profile( string role, bool allowed )
    {
        var ran = false;

        var command = new TestPipelineFactory( new RoleProfile( role ) )
            .Create<string, int>( builder => builder.Pipe( ( _, argument ) =>
            {
                ran = true;
                return argument.Length;
            } ) );

        var context = CreateContext();
        var result = await command( context, "input" );

        Assert.AreEqual( allowed, ran );
        Assert.AreEqual( allowed ? 5 : 0, result );
        Assert.AreEqual( !allowed, context.IsCanceled );
        Assert.IsFalse( context.IsError );
    }

    [TestMethod]
    public async Task WithAuth_should_validate_claims_in_a_procedure()
    {
        var ran = false;

        var command = new TestPipelineFactory( new RoleProfile( "writer" ) )
            .CreateProcedure<string, string>( builder => builder.Call( ( _, _ ) => ran = true ) );

        var context = CreateContext();
        await command( context, "input" );

        Assert.IsFalse( ran );
        Assert.IsTrue( context.IsCanceled );
    }

    [TestMethod]
    [DataRow( "reader", "writer" )]
    [DataRow( "writer", "reader" )]
    public async Task WithAuth_should_require_every_profile_check_to_pass( string first, string second )
    {
        var ran = false;

        var command = new TestPipelineFactory( new RoleProfile( first ), new RoleProfile( second ) )
            .Create<string, string>( builder => builder.Call( ( _, _ ) => ran = true ) );

        var context = CreateContext();
        await command( context, "input" );

        Assert.IsFalse( ran );
        Assert.IsTrue( context.IsCanceled );
    }

    [TestMethod]
    public async Task WithAuth_should_run_the_check_once_inside_earlier_hooks_and_all_wraps()
    {
        var log = new List<string>();

        var command = new TestPipelineFactory(
                new TraceProfile( "first", log ),
                new RoleProfile( "reader", log ),
                new TraceProfile( "last", log )
            )
            .Create<string, string>( builder => builder
                .Call( ( _, _ ) => log.Add( "step 1" ) )
                .Call( ( _, _ ) => log.Add( "step 2" ) )
            );

        await command( CreateContext(), "input" );

        string[] expected =
        [
            "last wrap", "first wrap",
            "first hook", "check",
            "last hook", "first hook", "step 1",
            "last hook", "first hook", "step 2"
        ];

        CollectionAssert.AreEqual( expected, log );
    }

    [TestMethod]
    [DataRow( true )]
    [DataRow( false )]
    public async Task RequireAuth_should_run_before_a_cache_wrap_in_any_profile_order( bool authFirst )
    {
        var cache = new CacheProfile();
        var auth = new RequireRoleProfile( "reader" );

        var command = (authFirst ? new TestPipelineFactory( auth, cache ) : new TestPipelineFactory( cache, auth ))
            .Create<string, string>( builder => builder.Pipe( ( _, _ ) => "secret" ) );

        // fill the cache as a principal that has the claim
        Assert.AreEqual( "secret", await command( CreateContext(), "input" ) );
        Assert.AreEqual( 1, cache.Count );

        var denied = CreateContext( new ClaimsPrincipal( new ClaimsIdentity() ) );

        Assert.IsNull( await command( denied, "input" ) );
        Assert.IsTrue( denied.IsCanceled );
        Assert.IsFalse( denied.IsError );
    }

    [TestMethod]
    [DataRow( "reader", "writer" )]
    [DataRow( "writer", "reader" )]
    public async Task RequireAuth_should_require_every_profile_check_to_pass( string first, string second )
    {
        var ran = false;

        var command = new TestPipelineFactory( new RequireRoleProfile( first ), new RequireRoleProfile( second ) )
            .CreateProcedure<string, string>( builder => builder.Call( ( _, _ ) => ran = true ) );

        var context = CreateContext();
        await command( context, "input" );

        Assert.IsFalse( ran );
        Assert.IsTrue( context.IsCanceled );
    }

    [TestMethod]
    [DataRow( "reader", true )]
    [DataRow( "test", false )]
    public async Task RequireAuth_should_check_the_pipeline_input_in_a_chain( string input, bool allowed )
    {
        var command = PipelineFactory
            .Start<string>()
            .Pipe( ( _, argument ) => argument.Length )
            .RequireAuth( ( _, argument, claimsPrincipal ) => claimsPrincipal.HasClaim( "Role", argument ) )
            .Build();

        var context = CreateContext();
        var result = await command( context, input );

        Assert.AreEqual( allowed ? 6 : 0, result );
        Assert.AreEqual( !allowed, context.IsCanceled );
    }

    [TestMethod]
    public async Task RequireAuth_should_fail_closed_when_there_is_no_principal()
    {
        var ran = false;

        var command = new TestPipelineFactory( new RequireRoleProfile( "reader" ) )
            .Create<string, string>( builder => builder.Call( ( _, _ ) => ran = true ) );

        var context = PipelineContextFactory.CreateFactory( new ServiceContainer(), true ).Create( Substitute.For<ILogger>() );
        await command( context, "input" );

        Assert.IsFalse( ran );
        Assert.IsTrue( context.IsError );
    }

    private static IPipelineContext CreateContext( ClaimsPrincipal? claimsPrincipal = null )
    {
        var container = new ServiceContainer();
        container.AddService( typeof( IClaimsPrincipalAccessor ), new TestClaimsPrincipalAccessor( claimsPrincipal ?? ClaimsPrincipalFixture.Next() ) );

        return PipelineContextFactory.CreateFactory( container, true ).Create( Substitute.For<ILogger>() );
    }

    private class TestPipelineFactory( params PipelineProfile[] profiles ) : ComposedPipelineFactory( profiles );

    private class AuthProfile : PipelineProfile
    {
        public override IPipelineStartBuilder<TStart, TStart> OnStart<TStart>( IPipelineStartBuilder<TStart, TStart> builder ) =>
            builder.WithAuth();
    }

    private class RoleProfile( string role, List<string>? log = null ) : PipelineProfile
    {
        public override IPipelineStartBuilder<TStart, TStart> OnStart<TStart>( IPipelineStartBuilder<TStart, TStart> builder ) =>
            builder.WithAuth( ( _, _, claimsPrincipal ) =>
            {
                log?.Add( "check" );
                return claimsPrincipal.HasClaim( "Role", role );
            } );
    }

    private class RequireRoleProfile( string role ) : PipelineProfile
    {
        public override IPipelineBuilder<TStart, TOutput> OnAuthorize<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder ) =>
            builder.RequireAuth( ( _, _, claimsPrincipal ) => claimsPrincipal.HasClaim( "Role", role ) );
    }

    private class CacheProfile : PipelineProfile
    {
        private readonly Dictionary<object, object> _cache = [];

        public int Count => _cache.Count;

        public override IPipelineBuilder<TStart, TOutput> OnBuild<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder ) =>
            builder.WrapAsync( async ( context, argument, next ) =>
            {
                if ( _cache.TryGetValue( argument!, out var cached ) )
                    return (TOutput) cached;

                var result = await next( context, argument );
                _cache[argument!] = result!;
                return result;
            } );
    }

    private class TraceProfile( string name, List<string> log ) : PipelineProfile
    {
        public override IPipelineStartBuilder<TStart, TStart> OnStart<TStart>( IPipelineStartBuilder<TStart, TStart> builder ) =>
            builder.HookAsync( async ( context, argument, next ) =>
            {
                log.Add( $"{name} hook" );
                return await next( context, argument );
            } );

        public override IPipelineBuilder<TStart, TOutput> OnBuild<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder ) =>
            builder.WrapAsync( async ( context, argument, next ) =>
            {
                log.Add( $"{name} wrap" );
                return await next( context, argument );
            } );
    }

    private class TestClaimsPrincipalAccessor( ClaimsPrincipal claimsPrincipal ) : IClaimsPrincipalAccessor
    {
        public ClaimsPrincipal ClaimsPrincipal => claimsPrincipal;
    }
}
