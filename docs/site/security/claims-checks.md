---
title: Claims Checks
description: "Protect pipelines with RequireAuth, WithAuth, and PipeIfClaim, use ASP.NET Core policies, and check who owns a resource."
parent: Security
nav_order: 2
---

# Claims Checks

## RequireAuth

`RequireAuth` surrounds everything before it in the chain, and runs it only when the check returns `true`. The check receives the context,
the input of the pipeline, and the user:

```csharp
using System.Security.Claims;
using Hyperbee.Pipeline.Auth;

var provider = services
    .AddClaimPrincipalAccessor( new FixedUser( "clerk" ) )
    .BuildServiceProvider();

var refund = PipelineFactory
    .Start<decimal>()
    .Call( ( ctx, amount ) => Console.WriteLine( $"Refunded {amount}" ) )
    .RequireAuth( ( ctx, amount, user ) => user.HasClaim( "role", "manager" ) || amount <= 50 )
    .Build();

var contextFactory = PipelineContextFactory.CreateFactory( provider, resetFactory: true );

await refund( contextFactory.Create( logger ), 20 );

var context = contextFactory.Create( logger );
await refund( context, 500 );

Console.WriteLine( ((IStatusCodeHttpResult) context.CancellationValue).StatusCode );

public class FixedUser( string role ) : IClaimsPrincipalAccessor
{
    public ClaimsPrincipal ClaimsPrincipal { get; } =
        new( new ClaimsIdentity( [new Claim( "role", role )], authenticationType: "Example" ) );
}
```

```text title="Output"
Refunded 20
403
```

**Place it last.** A wrap added after `RequireAuth` surrounds the check and starts before it. A wrap that returns a cached result would then
skip the check. In a [profile](../pipeline-profiles.html#checking-claims-in-a-profile), `OnAuthorize` takes care of the order.

## WithAuth

`WithAuth` with a check goes at the start of the chain. The check is a step, and runs before the steps after it:

```csharp
using Hyperbee.Pipeline.Auth;

var pipeline = PipelineFactory
    .Start<string>()
    .WithAuth( ( ctx, arg, user ) => user.HasClaim( "role", "reader" ) )
    .Pipe( ( ctx, arg ) => $"report for {arg}" )
    .Build();
```

Because the check is a step, every wrap starts before it. A transaction would begin for a denied call, and a wrap that does not call `next`
skips the check. Use `RequireAuth` when the pipeline has wraps, or might get them later.

`WithAuth()` without a check only loads the user. **It does not deny anyone.**

## PipeIfClaim

`PipeIfClaim` runs a child pipeline when the user has a claim. Others continue with the value unchanged:

```csharp
using System.Security.Claims;
using Hyperbee.Pipeline.Auth;

var pipeline = PipelineFactory
    .Start<Order>()
    .PipeIfClaim( new Claim( "tier", "gold" ), builder => builder
        .Pipe( ( ctx, order ) => order with { Total = order.Total * 0.9m } )
    )
    .Build();
```

The child must return the type that it received, as with [`PipeIf`](../syntax/conditional-flow.html#keep-the-type-the-same). To deny access,
use `RequireAuth`.

## Check Who Owns the Resource

Some checks need the record. Load it, and check it in the same step:

```csharp
using Hyperbee.Pipeline.Auth;
using Hyperbee.Pipeline.Validation;

public class GetOwnOrderPipeline( IOrderStore store )
{
    public FunctionAsync<Guid, Order> Create()
    {
        return PipelineFactory
            .Start<Guid>()
            .PipeAsync( LoadOwnOrderAsync )
            .RequireAuth( ( ctx, id, user ) => user.Identity?.IsAuthenticated == true )
            .Build();
    }

    private async Task<Order> LoadOwnOrderAsync( IPipelineContext context, Guid id )
    {
        var order = await store.FindAsync( id, context.CancellationToken );
        var customerId = context.GetClaimsPrincipal().FindFirst( "sub" )?.Value;

        if ( order is not null && order.CustomerId == customerId )
            return order;

        context.FailAfter( new NotFoundValidationFailure( "Id", $"Order {id} was not found." ) );
        return null;
    }
}
```

The answer is the same when the order does not exist and when it belongs to someone else. A `ForbiddenValidationFailure` would tell
the caller that the order exists.

## Use ASP.NET Core Policies

If your rules are already written as authorization policies, call them from a wrap. A profile can inject `IAuthorizationService`:

```csharp
using Hyperbee.Pipeline.Auth;
using Microsoft.AspNetCore.Authorization;

public class ShippingProfile( IAuthorizationService authorization ) : PipelineProfile
{
    public override IPipelineBuilder<TStart, TOutput> OnAuthorize<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder )
    {
        return builder.WrapAsync( async ( context, argument, next ) =>
        {
            var user = context.GetClaimsPrincipal();
            var decision = await authorization.AuthorizeAsync( user, argument, "CanShip" );

            if ( decision.Succeeded )
                return await next( context, argument );

            context.CancelAfter( Results.Problem( statusCode: user.Identity?.IsAuthenticated == true ? 403 : 401 ) );
            return default;
        } );
    }
}
```

The input of the pipeline is passed as the resource, so a policy can look at it.

## Return Another Response

Cancel with your own value in the check. It replaces the 401 or 403:

```csharp
using Hyperbee.Pipeline.Auth;

var pipeline = PipelineFactory
    .Start<Guid>()
    .PipeAsync( async ( ctx, id ) => await store.FindAsync( id, ctx.CancellationToken ) )
    .RequireAuth( ( ctx, id, user ) =>
    {
        if ( user.HasClaim( "permission", "orders:read" ) )
            return true;

        ctx.CancelAfter( Results.NotFound() );
        return false;
    } )
    .Build();
```

## Composed Commands

Each command runs its own check, wherever it is used. When a command that is used as a step denies the user, the outer pipeline stops,
and `ToResult` returns the 401 or 403 of the inner one. The steps that already ran are not undone, so check the permission on the
outer command too when they have side effects.

In [`WaitAll`](../syntax/parallel.html#pass-on-cancellation-too), a denial stays in its branch until the reducer passes it on.
