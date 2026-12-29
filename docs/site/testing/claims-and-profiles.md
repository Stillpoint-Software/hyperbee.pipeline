---
title: Claims and Profiles
description: "Test claims checks with a user of your choice, and run commands with the profiles that production uses."
parent: Testing
nav_order: 1
---

# Claims and Profiles

Commands often get their claims checks and middleware from a [profile](../pipeline-profiles.html). Test them together, since that is how they run.

## Test Claims Checks

Give the fixture a user, and test at least one caller who should be denied:

```csharp
using System.Security.Claims;
using Hyperbee.Pipeline.Auth;
using Hyperbee.Pipeline.TestHelpers;

var contextFactory = new PipelineContextFactoryFixture()
    .WithServices( services => services.AddClaimPrincipalAccessor( new TestUser( "reader" ) ) )
    .Create();

var pipeline = PipelineFactory
    .Start<string>()
    .Call( ( ctx, arg ) => Console.WriteLine( "Never reached" ) )
    .RequireAuth( ( ctx, arg, user ) => user.HasClaim( "role", "admin" ) )
    .Build();

var context = contextFactory.Create( logger );
await pipeline( context, "x" );

Console.WriteLine( ((IStatusCodeHttpResult) context.CancellationValue).StatusCode ); // 403

public class TestUser( string role ) : IClaimsPrincipalAccessor
{
    public ClaimsPrincipal ClaimsPrincipal { get; } =
        new( new ClaimsIdentity( [new Claim( "role", role )], authenticationType: "Test" ) );
}
```

## Test the Middleware Too

Create the pipeline factory from the real profiles. The test then covers the middleware that production uses:

```csharp
public class RetryProfile : PipelineProfile;

public class DefaultProfile : PipelineProfile;

public interface IHttpPipelineFactory : IComposedPipelineFactory;

public class HttpPipelineFactory( RetryProfile retry, DefaultProfile common )
    : ComposedPipelineFactory( retry, common ), IHttpPipelineFactory;

public static class TestPipelines
{
    public static IHttpPipelineFactory Http() => new HttpPipelineFactory( new RetryProfile(), new DefaultProfile() );
}
```
