using System.Security.Claims;
using Hyperbee.Pipeline.AspNetCore.Extensions;
using Hyperbee.Pipeline.Commands;
using Hyperbee.Pipeline.Context;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Hyperbee.Pipeline.Auth.Tests;

// What the caller gets when a claims check fails. WithAuth checks in a step and RequireAuth in a wrap; both must
// deny the call in the same way.

[TestClass]
public class PipelineAuthDeniedTests
{
    private const bool Authenticated = true;
    private const bool Anonymous = false;

    [TestMethod]
    [DataRow( "WithAuth", Anonymous, 401 )]
    [DataRow( "WithAuth", Authenticated, 403 )]
    [DataRow( "RequireAuth", Anonymous, 401 )]
    [DataRow( "RequireAuth", Authenticated, 403 )]
    public async Task Denied_command_should_map_to_status_and_return_default( string method, bool authenticated, int expected )
    {
        await AssertDenied( ( _, _ ) => 5 );
        await AssertDenied( ( _, _ ) => "secret" );
        await AssertDenied( ( _, _ ) => new Secret( "secret" ) );

        async Task AssertDenied<TOutput>( Function<string, TOutput> step )
        {
            var ran = false;
            var command = Secure( method, ( context, argument ) => { ran = true; return step( context, argument ); }, Deny ).Build();

            var context = CreateContext( authenticated );
            var result = await command( context, "input" );

            Assert.IsFalse( ran );
            Assert.AreEqual( default, result );
            Assert.IsTrue( context.IsCanceled );
            Assert.IsFalse( context.IsError );
            Assert.AreEqual( expected, StatusCode( context, result ) );
        }
    }

    [TestMethod]
    [DataRow( "WithAuth", Anonymous, 401 )]
    [DataRow( "WithAuth", Authenticated, 403 )]
    [DataRow( "RequireAuth", Anonymous, 401 )]
    [DataRow( "RequireAuth", Authenticated, 403 )]
    public async Task Denied_procedure_should_map_to_status( string method, bool authenticated, int expected )
    {
        var command = Secure( method, ( _, argument ) => argument, Deny ).BuildAsProcedure();

        var context = CreateContext( authenticated );
        await command( context, "input" );

        var result = new CommandResult { Context = context, CommandType = typeof( PipelineAuthDeniedTests ) }.ToResult();

        Assert.AreEqual( expected, ((IStatusCodeHttpResult) result).StatusCode );
    }

    [TestMethod]
    [DataRow( "WithAuth" )]
    [DataRow( "RequireAuth" )]
    public async Task Allowed_command_should_map_to_success( string method )
    {
        var command = Secure( method, ( _, _ ) => "secret", ( _, _, _ ) => true ).Build();

        var context = CreateContext( Authenticated );
        var result = await command( context, "input" );

        Assert.AreEqual( "secret", result );
        Assert.AreEqual( 200, StatusCode( context, result ) );
    }

    [TestMethod]
    [DataRow( "WithAuth" )]
    [DataRow( "RequireAuth" )]
    public async Task Denied_command_should_keep_the_value_when_the_check_cancels_with_its_own( string method )
    {
        var command = Secure( method, ( _, _ ) => 5, ( context, _, _ ) =>
        {
            context.CancelAfter( Results.NotFound() );
            return false;
        } ).Build();

        var context = CreateContext( Authenticated );
        var result = await command( context, "input" );

        Assert.IsFalse( context.IsError );
        Assert.AreEqual( 404, StatusCode( context, result ) );
    }

    [TestMethod]
    [DataRow( "WithAuth" )]
    [DataRow( "RequireAuth" )]
    public async Task Denied_command_should_deny_the_command_that_composes_it( string method )
    {
        var ran = false;
        var inner = Secure( method, ( _, _ ) => "secret", Deny ).Build();

        var outer = PipelineFactory
            .Start<string>()
            .PipeAsync( inner )
            .Pipe( ( _, _ ) => { ran = true; return 5; } )
            .Build();

        var context = CreateContext( Authenticated );
        var result = await outer( context, "input" );

        Assert.IsFalse( ran );
        Assert.AreEqual( 0, result );
        Assert.AreEqual( 403, StatusCode( context, result ) );
    }

    [TestMethod]
    public async Task Denied_command_should_write_the_response()
    {
        var command = Secure( "RequireAuth", ( _, _ ) => 5, Deny ).Build();

        var context = CreateContext( Authenticated );
        await command( context, "input" );

        using var body = new MemoryStream();
        var httpContext = new DefaultHttpContext { RequestServices = new ServiceCollection().AddLogging().BuildServiceProvider() };
        httpContext.Response.Body = body;

        await ToResult( context, 0 ).ExecuteAsync( httpContext );

        Assert.AreEqual( 403, httpContext.Response.StatusCode );
        StringAssert.Contains( System.Text.Encoding.UTF8.GetString( body.ToArray() ), "Forbidden" );
    }

    private static bool Deny( IPipelineContext context, string argument, ClaimsPrincipal claimsPrincipal ) => false;

    private static IPipelineBuilder<string, TOutput> Secure<TOutput>(
        string method,
        Function<string, TOutput> step,
        Func<IPipelineContext, string, ClaimsPrincipal, bool> validateClaims )
    {
        var start = PipelineFactory.Start<string>();

        return method == "WithAuth"
            ? start.WithAuth( validateClaims ).Pipe( step )
            : start.Pipe( step ).RequireAuth( validateClaims );
    }

    private static IResult ToResult<TOutput>( IPipelineContext context, TOutput result ) =>
        new CommandResult<TOutput> { Context = context, Result = result, CommandType = typeof( PipelineAuthDeniedTests ) }.ToResult();

    private static int? StatusCode<TOutput>( IPipelineContext context, TOutput result ) =>
        ((IStatusCodeHttpResult) ToResult( context, result )).StatusCode;

    private static IPipelineContext CreateContext( bool authenticated )
    {
        var principal = new ClaimsPrincipal( new ClaimsIdentity( authenticated ? "test" : null ) );
        var services = new ServiceCollection().AddClaimPrincipalAccessor( new TestClaimsPrincipalAccessor( principal ) );

        return new PipelineContext { ServiceProvider = services.BuildServiceProvider() };
    }

    private record Secret( string Value );

    private class TestClaimsPrincipalAccessor( ClaimsPrincipal claimsPrincipal ) : IClaimsPrincipalAccessor
    {
        public ClaimsPrincipal ClaimsPrincipal => claimsPrincipal;
    }
}
