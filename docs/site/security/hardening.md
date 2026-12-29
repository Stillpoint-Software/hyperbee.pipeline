---
title: Hardening
description: "Keep caches, logs, error responses, and parallel branches from weakening the security of your pipelines."
parent: Security
nav_order: 3
---

# Hardening

A claims check is only as good as the code around it. This page lists what to look for in a review.

## Cache After the Check

A cache that finds a result skips everything inside it. If that includes a claims check, the first allowed call opens the result to
everyone:

```text
unsafe:  PipeCacheAsync( cached => cached.PipeAsync( securedCommand ) )
```

Check in the pipeline that owns the cache. The check then runs on every call:

```csharp
using Hyperbee.Pipeline.Auth;
using Hyperbee.Pipeline.Caching;

public class CachedReport( ICommandFunction<string, string> buildReport )
{
    public FunctionAsync<string, string> Create()
    {
        return PipelineFactory
            .Start<string>()
            .PipeCacheAsync(
                cached => cached.PipeAsync( buildReport ),
                ( month, _ ) => new PipelineMemoryCacheOptions
                {
                    Key = $"report/{month}",
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes( 5 )
                }
            )
            .RequireAuth( ( ctx, month, user ) => user.HasClaim( "permission", "reports:read" ) )
            .Build();
    }
}
```

If the result depends on the user, put the user in the key. By default the key is only the input. See [Caching](../caching.html).

## Audit Denied Calls

A denied call never reaches the middleware that logs and traces your commands. That keeps those records clean, but denied calls are
often what an auditor asks about.

Put the audit in `OnAuthorize` of a profile that comes last. The last profile is the outermost, so it surrounds the checks of the others:

```csharp
using System.Security.Claims;
using Hyperbee.Pipeline.Auth;

var provider = services
    .AddClaimPrincipalAccessor( new FixedUser( "clerk" ) )
    .BuildServiceProvider();

var pipelines = new AdminPipelineFactory( new AdminProfile(), new AuditProfile() );

var deleteUser = pipelines.Create<string, string>( builder =>
    builder
        .Call( ( ctx, userId ) => Console.WriteLine( $"Deleted {userId}" ) )
);

var context = PipelineContextFactory.CreateFactory( provider, resetFactory: true ).Create( logger );
await deleteUser( context, "u-7" );

public class AdminProfile : PipelineProfile
{
    public override IPipelineBuilder<TStart, TOutput> OnAuthorize<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder )
    {
        return builder.RequireAuth( ( ctx, argument, user ) => user.HasClaim( "role", "admin" ) );
    }
}

public class AuditProfile : PipelineProfile
{
    public override IPipelineBuilder<TStart, TOutput> OnAuthorize<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder )
    {
        return builder.WrapAsync( async ( context, argument, next ) =>
        {
            var result = await next( context, argument );

            if ( context.CancellationValue is IStatusCodeHttpResult { StatusCode: 401 or 403 } denied )
            {
                var user = context.GetClaimsPrincipal().FindFirst( "sub" )?.Value ?? "anonymous";
                Console.WriteLine( $"DENIED {denied.StatusCode} user={user} operation={typeof( TStart ).Name}" );
            }

            return result;
        } );
    }
}

public class AdminPipelineFactory( AdminProfile admin, AuditProfile audit )
    : ComposedPipelineFactory( admin, audit );

public class FixedUser( string role ) : IClaimsPrincipalAccessor
{
    public ClaimsPrincipal ClaimsPrincipal { get; } =
        new( new ClaimsIdentity( [new Claim( "sub", "u-1" ), new Claim( "role", role )], authenticationType: "Example" ) );
}
```

```text title="Output"
DENIED 403 user=u-1 operation=String
```

Write to your audit log in place of the console.

## Keep Sensitive Data Out of Responses

By default, the response for a validation failure contains `attemptedValue`: the value that was rejected. For a password or a token, that
sends the secret back to the client, and into every log on the way.

Leave it out with a [result mapper](../aspnetcore/result-mapper.html):

```csharp
using Hyperbee.Pipeline.AspNetCore;
using Hyperbee.Pipeline.Validation;

public class SafeResultMapper : ResultMapper
{
    public override IResult MapValidationFailures( IEnumerable<IValidationFailure> failures, int statusCode )
    {
        var errors = failures.Select( failure => new { failure.PropertyName, failure.ErrorMessage } );

        return Results.Problem(
            statusCode: statusCode,
            extensions: new Dictionary<string, object> { ["errors"] = errors.ToArray() } );
    }
}
```

Exceptions are safe by default. `ToResult` answers with a generic 500, and never with the message. The exception is
[`WithExceptionHandling`](../middleware/exception-handling.html), which copies the message of a mapped exception into the response.

## Keep Sensitive Data Out of Logs

A hook sees every value in the pipeline. Log the name of the step, and not `argument` or `result`. If you need to see values while you
debug, put that in a profile that only the development environment uses. See
[Replace a profile per environment](../pipeline-profiles.html#replace-a-profile-per-environment).

## Do Not Trust a Missing Value

- `ValidateAsync` lets `null` through. See [Validation Steps](../validation/steps.html#validate-the-current-value).
- `context.IsValid()` is `true` when nothing was validated. Use `context.Success` to decide whether an operation was completed.

## Pass Denials Out of Parallel Branches

A command that is denied in a branch of `WaitAll` cancels only its branch. Unless the reducer passes that on, the outer pipeline reports
success. Use the helper in [Parallel Execution](../syntax/parallel.html#pass-on-cancellation-too).

## Checklist

- Every command that changes or reveals data has a check, preferably through a profile.
- `RequireAuth` is the last call before `Build`.
- Checks come before caches, and cache keys contain what the result depends on.
- Tests cover the denied case. See [Test claims checks](../testing/claims-and-profiles.html#test-claims-checks).
- Responses and logs do not contain rejected values.
