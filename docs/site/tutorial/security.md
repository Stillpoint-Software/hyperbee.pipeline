---
title: "4. Secure the Commands"
description: "Part 4 of the tutorial: authenticate callers with JWTs and check their claims inside the pipeline with RequireAuth."
parent: "Tutorial: Order Service"
nav_order: 4
---

# 4. Secure the Commands

ASP.NET Core finds out who the caller is. The command decides whether they may run it. Keeping that check in the command means
it applies wherever the command is used, not only behind one endpoint.

## Add the Packages

```bash
dotnet add package Hyperbee.Pipeline.Auth
dotnet add package Microsoft.AspNetCore.Authentication.JwtBearer
```

If the second command picks a version for a newer .NET than yours, add `--version` with the version of your SDK, such as
`--version 10.0.0`.

## Name the Permissions

```csharp title="Security/Permissions.cs"
using System.Security.Claims;

namespace OrderService.Security;

public static class Permissions
{
    public const string ClaimType = "permission";

    public const string ReadOrders = "orders:read";
    public const string WriteOrders = "orders:write";

    public static bool HasPermission( this ClaimsPrincipal user, string permission )
    {
        return user.HasClaim( ClaimType, permission );
    }
}
```

## Check the Claims

`RequireAuth` is middleware that surrounds everything before it in the chain. When the check returns `false`, none of it
runs. Add it as the last call before `Build`:

```csharp title="Orders/PlaceOrderCommand.cs" ins={2,6,28-30}
using Hyperbee.Pipeline;
using Hyperbee.Pipeline.Auth;
using Hyperbee.Pipeline.Commands;
using Hyperbee.Pipeline.Context;
using Hyperbee.Pipeline.Validation;
using OrderService.Security;

namespace OrderService.Orders;

public interface IPlaceOrderCommand : ICommandFunction<PlaceOrder, Order>;

public class PlaceOrderCommand(
    IOrderStore store,
    IPipelineContextFactory pipelineContextFactory,
    ILogger<PlaceOrderCommand> logger
) : CommandFunction<PlaceOrder, Order>( pipelineContextFactory, logger ), IPlaceOrderCommand
{
    protected override FunctionAsync<PlaceOrder, Order> CreatePipeline()
    {
        return PipelineFactory
            .Start<PlaceOrder>()
            .ValidateAsync()
            .Pipe( PriceOrder )
            .PipeIf( QualifiesForDiscount, discount => discount
                .Pipe( ApplyDiscount )
            )
            .CallAsync( SaveOrderAsync )
            // Last in the chain, so it runs first.
            // A denied caller learns nothing about validation.
            .RequireAuth( ( ctx, request, user ) => user.HasPermission( Permissions.WriteOrders ) )
            .Build();
    }

    private static Order PriceOrder( IPipelineContext context, PlaceOrder request )
    {
        var total = request.Lines.Sum( line => line.Quantity * line.UnitPrice );
        return new Order( Guid.NewGuid(), request.CustomerId, total );
    }

    private static bool QualifiesForDiscount( IPipelineContext context, Order order )
    {
        return order.Total >= 100;
    }

    private static Order ApplyDiscount( IPipelineContext context, Order order )
    {
        return order with { Total = order.Total * 0.9m };
    }

    private async Task SaveOrderAsync( IPipelineContext context, Order order )
    {
        await store.SaveAsync( order, context.CancellationToken );
        context.Logger?.LogInformation( "Saved order {OrderId}", order.Id );
    }
}
```

Do the same in `GetOrderCommand`, with the other permission:

```csharp title="Orders/GetOrderCommand.cs" ins={2,6,25}
using Hyperbee.Pipeline;
using Hyperbee.Pipeline.Auth;
using Hyperbee.Pipeline.Commands;
using Hyperbee.Pipeline.Context;
using Hyperbee.Pipeline.Validation;
using OrderService.Security;

namespace OrderService.Orders;

public record GetOrder( Guid Id );

public interface IGetOrderCommand : ICommandFunction<GetOrder, Order?>;

public class GetOrderCommand(
    IOrderStore store,
    IPipelineContextFactory pipelineContextFactory,
    ILogger<GetOrderCommand> logger
) : CommandFunction<GetOrder, Order?>( pipelineContextFactory, logger ), IGetOrderCommand
{
    protected override FunctionAsync<GetOrder, Order?> CreatePipeline()
    {
        return PipelineFactory
            .Start<GetOrder>()
            .PipeAsync( FindOrderAsync )
            .RequireAuth( ( ctx, request, user ) => user.HasPermission( Permissions.ReadOrders ) )
            .Build();
    }

    private async Task<Order?> FindOrderAsync( IPipelineContext context, GetOrder request )
    {
        var order = await store.FindAsync( request.Id, context.CancellationToken );

        if ( order is null )
            context.FailAfter( new NotFoundValidationFailure( nameof( GetOrder.Id ), $"Order {request.Id} was not found." ) );

        return order;
    }
}
```

## Set Up Authentication

Add JWT authentication, and register the accessor that gives pipelines the current user:

```csharp title="Program.cs" ins={3,12-14,27}
using Hyperbee.Pipeline;
using Hyperbee.Pipeline.AspNetCore.Extensions;
using Hyperbee.Pipeline.Auth;
using Hyperbee.Pipeline.Validation;
using Hyperbee.Pipeline.Validation.FluentValidation;
using OrderService.Orders;

var builder = WebApplication.CreateBuilder( args );

builder.Services.AddSingleton<IOrderStore, InMemoryOrderStore>();

builder.Services.AddAuthentication().AddJwtBearer();
builder.Services.AddHttpContextAccessor();
builder.Services.AddClaimPrincipalAccessor();

builder.Services.AddPipeline( includeAllServices: true );
builder.Services.AddPipelineCommands();
builder.Services.AddPipelineValidation( config => config
    .UseFluentValidation( options => options
        .ScanAssembly( typeof( PlaceOrderValidator ).Assembly, ServiceLifetime.Singleton )
    )
);

var app = builder.Build();

// Fills in HttpContext.User from the token.
app.UseAuthentication();

app.MapPost( "/orders", async ( PlaceOrder request, IPlaceOrderCommand command, CancellationToken cancellation ) =>
{
    var result = await command.ExecuteAsync( request, cancellation );
    return result.ToResult( order => Results.Created( $"/orders/{order.Id}", order ) );
} );

app.MapGet( "/orders/{id:guid}", async ( Guid id, IGetOrderCommand command, CancellationToken cancellation ) =>
{
    var result = await command.ExecuteAsync( new GetOrder( id ), cancellation );
    return result.ToResult();
} );

app.Run();
```

The endpoints did not change. `ToResult` returns the response for a denied call too.

## Run It

`dotnet user-jwts` creates tokens for local development. Create one that may read orders, and one that may
place them:

```bash
READER=$(dotnet user-jwts create --name reader --claim permission=orders:read --output token)
WRITER=$(dotnet user-jwts create --name writer --claim permission=orders:write --output token)
```

Start the service, and place an order without a token, as the reader, and as the writer:

```bash
for token in "" "$READER" "$WRITER"; do
  curl -s -o /dev/null -w "%{http_code}\n" http://localhost:5080/orders \
    -H "Authorization: Bearer $token" \
    -H "Content-Type: application/json" \
    -d '{"customerId":"c-1","lines":[{"sku":"A1","quantity":2,"unitPrice":100}]}'
done
```

```text
401
403
201
```

A caller who is not authenticated gets a `401`. One who is, but lacks the permission, gets a `403`. To read the order back, use
the reader's token.

## Next

Both commands repeat the same kind of check, and it is easy to forget in the next one.
[Part 5](profiles.html) moves it out of the commands.

To read more, see [Security](../security.html).
