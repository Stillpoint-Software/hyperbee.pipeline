---
title: The Current User
description: "Give pipelines the current ClaimsPrincipal from ASP.NET Core, a message, or a background job with IClaimsPrincipalAccessor."
parent: Security
nav_order: 1
---

# The Current User

A pipeline gets the user from an `IClaimsPrincipalAccessor`:

```cs
public interface IClaimsPrincipalAccessor
{
    public ClaimsPrincipal ClaimsPrincipal { get; }
}
```

## In a Web Application

The accessor for ASP.NET Core reads `HttpContext.User`:

```csharp
using Hyperbee.Pipeline.Auth;

builder.Services.AddHttpContextAccessor();
builder.Services.AddClaimPrincipalAccessor();
builder.Services.AddPipeline( includeAllServices: true );
```

`HttpContext.User` is filled in by the authentication middleware, so configure authentication as usual.

If you [select the services](../dependency-injection.html#selected-services) of the context yourself, forward the accessor:

```csharp
using Hyperbee.Pipeline.Auth;

services.AddPipeline( ( factoryServices, rootProvider ) =>
{
    factoryServices.ProxyService<IClaimsPrincipalAccessor>( rootProvider );
} );
```

## Elsewhere

A message handler or a background job has no `HttpContext`. The accessor above fails there, and so does the check: the pipeline
records an error, and the steps do not run.

Write an accessor that knows the user. This one holds it for the current async flow:

```csharp
using System.Security.Claims;
using Hyperbee.Pipeline.Auth;

public class AmbientClaimsAccessor : IClaimsPrincipalAccessor
{
    private static readonly AsyncLocal<ClaimsPrincipal> Current = new();

    private static readonly ClaimsPrincipal Anonymous = new( new ClaimsIdentity() );

    public ClaimsPrincipal ClaimsPrincipal => Current.Value ?? Anonymous;

    public static void Set( ClaimsPrincipal user ) => Current.Value = user;
}

public class CloseAccountHandler( ICommandProcedure<string> closeAccount )
{
    public async Task HandleAsync( string accountId, string sentBy, CancellationToken cancellation )
    {
        var identity = new ClaimsIdentity( [new Claim( "sub", sentBy ), new Claim( "role", "system" )], authenticationType: "Message" );
        AmbientClaimsAccessor.Set( new ClaimsPrincipal( identity ) );

        await closeAccount.ExecuteAsync( accountId, cancellation );
    }
}
```

```csharp
using Hyperbee.Pipeline.Auth;

services.AddClaimPrincipalAccessor( new AmbientClaimsAccessor() );
```

- Return an anonymous principal, never `null`. A check on `null` throws.
- Pass an `authenticationType` when you create an identity. Without one, the user does not count as authenticated, and a denied call is
  a 401 in place of a 403.

## Read the User in a Step

`GetClaimsPrincipal` returns the user to any step or middleware:

```csharp
using Hyperbee.Pipeline.Auth;

var pipeline = PipelineFactory
    .Start<string>()
    .Pipe( ( ctx, note ) => $"{note} (by {ctx.GetClaimsPrincipal().Identity?.Name})" )
    .Build();
```

The user is read once per run, and then kept in `context.Items`. Composed commands share it.
