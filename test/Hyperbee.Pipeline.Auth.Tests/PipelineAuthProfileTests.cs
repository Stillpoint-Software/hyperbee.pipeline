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

    private static IPipelineContext CreateContext()
    {
        var container = new ServiceContainer();
        container.AddService( typeof( IClaimsPrincipalAccessor ), new TestClaimsPrincipalAccessor( ClaimsPrincipalFixture.Next() ) );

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
