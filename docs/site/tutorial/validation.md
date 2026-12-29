---
title: "3. Validate Input"
description: "Part 3 of the tutorial: validate requests with FluentValidation and map failures to HTTP problem responses with ToResult."
parent: "Tutorial: Order Service"
nav_order: 3
---

# 3. Validate Input

In this part you reject bad requests with a useful response, and let the library map every outcome of a command to HTTP.

## Add the Packages

```bash
dotnet add package Hyperbee.Pipeline.Validation.FluentValidation
dotnet add package Hyperbee.Pipeline.AspNetCore
```

## Write a Validator

This is an ordinary FluentValidation validator:

```csharp title="Orders/PlaceOrderValidator.cs"
using FluentValidation;

namespace OrderService.Orders;

public class PlaceOrderValidator : AbstractValidator<PlaceOrder>
{
    public PlaceOrderValidator()
    {
        RuleFor( x => x.CustomerId ).NotEmpty();
        RuleFor( x => x.Lines ).NotEmpty();

        RuleForEach( x => x.Lines ).ChildRules( line =>
        {
            line.RuleFor( x => x.Sku ).NotEmpty();
            line.RuleFor( x => x.Quantity ).GreaterThan( 0 );
            line.RuleFor( x => x.UnitPrice ).GreaterThanOrEqualTo( 0 );
        } );
    }
}
```

## Validate in the Pipeline

`ValidateAsync` is a step. It finds the validator for the current value, and cancels the pipeline when validation fails.
Put it first, so that no other step sees an invalid request:

```csharp title="Orders/PlaceOrderCommand.cs" ins={4,22-24}
using Hyperbee.Pipeline;
using Hyperbee.Pipeline.Commands;
using Hyperbee.Pipeline.Context;
using Hyperbee.Pipeline.Validation;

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
            // The order is priced, discounted, and saved
            // only when the request is valid.
            .ValidateAsync()
            .Pipe( PriceOrder )
            .PipeIf( QualifiesForDiscount, discount => discount
                .Pipe( ApplyDiscount )
            )
            .CallAsync( SaveOrderAsync )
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

## Report a Missing Order

Some failures are only known after a lookup. A step can record one with `FailAfter`. The failure type decides the HTTP
status, so a `NotFoundValidationFailure` becomes a `404`:

```csharp title="Orders/GetOrderCommand.cs" ins={4,30-33}
using Hyperbee.Pipeline;
using Hyperbee.Pipeline.Commands;
using Hyperbee.Pipeline.Context;
using Hyperbee.Pipeline.Validation;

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
            .Build();
    }

    private async Task<Order?> FindOrderAsync( IPipelineContext context, GetOrder request )
    {
        var order = await store.FindAsync( request.Id, context.CancellationToken );

        // FailAfter records the failure and cancels the pipeline.
        // Steps after this one do not run.
        if ( order is null )
            context.FailAfter( new NotFoundValidationFailure( nameof( GetOrder.Id ), $"Order {request.Id} was not found." ) );

        return order;
    }
}
```

## Map the Results

Register the validators, and replace the checks in each endpoint with `ToResult`:

```csharp title="Program.cs"
using Hyperbee.Pipeline;
using Hyperbee.Pipeline.AspNetCore.Extensions;
using Hyperbee.Pipeline.Validation;
using Hyperbee.Pipeline.Validation.FluentValidation;
using OrderService.Orders;

var builder = WebApplication.CreateBuilder( args );

builder.Services.AddSingleton<IOrderStore, InMemoryOrderStore>();

builder.Services.AddPipeline( includeAllServices: true );
builder.Services.AddPipelineCommands();
builder.Services.AddPipelineValidation( config => config
    .UseFluentValidation( options => options
        .ScanAssembly( typeof( PlaceOrderValidator ).Assembly, ServiceLifetime.Singleton )
    )
);

var app = builder.Build();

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

The function passed to `ToResult` runs only on success. Failures take another path, so it never sees a missing order.

:::caution
Register validators as singletons, as shown. The default lifetime of `ScanAssembly` is scoped, and the provider resolves
validators from the root container. ASP.NET Core rejects that in the development environment. See
[Validator lifetimes](../validation/fluentvalidation.html#validator-lifetimes).
:::

## Run It

Send an order with no lines:

```bash
curl -s http://localhost:5080/orders \
  -H "Content-Type: application/json" \
  -d '{"customerId":"","lines":[]}'
```

The response is a `422` with the problem details of each failure:

```json
{
  "type": "https://tools.ietf.org/html/rfc4918#section-11.2",
  "title": "Unprocessable Entity",
  "status": 422,
  "detail": "One or more validation errors occurred.",
  "errors": [
    {
      "propertyName": "CustomerId",
      "errorMessage": "'Customer Id' must not be empty.",
      "errorCode": "NotEmptyValidator",
      "attemptedValue": ""
    }
  ]
}
```

The real response has a second entry, for `Lines`. Reading an order that does not exist returns a `404` in the same format.

## Next

Anyone can call the service. [Part 4](security.html) checks who the caller is and what they may do.

To read more, see [Validation](../validation.html) and [ASP.NET Core](../aspnetcore.html).
