---
title: "1. Build a Pipeline"
description: "Part 1 of the tutorial: price an order with a pipeline, apply a conditional discount, and run it from an endpoint."
parent: "Tutorial: Order Service"
nav_order: 1
---

# 1. Build a Pipeline

In this part you write a pipeline that turns a request into a priced order, and run it from an HTTP endpoint.

## Define the Models

A pipeline passes a typed value from step to step. Define the types that this one uses:

```csharp title="Orders/Models.cs"
namespace OrderService.Orders;

public record OrderLine( string Sku, int Quantity, decimal UnitPrice );

public record PlaceOrder( string CustomerId, IReadOnlyList<OrderLine> Lines );

public record Order( Guid Id, string CustomerId, decimal Total );
```

## Write the Pipeline

Replace `Program.cs`:

```csharp title="Program.cs"
using Hyperbee.Pipeline;
using Hyperbee.Pipeline.Context;
using OrderService.Orders;

var builder = WebApplication.CreateBuilder( args );
var app = builder.Build();

var placeOrder = PipelineFactory
    .Start<PlaceOrder>()
    .Pipe( ( ctx, request ) => new Order(
        Guid.NewGuid(),
        request.CustomerId,
        request.Lines.Sum( line => line.Quantity * line.UnitPrice )
    ) )
    .PipeIf( ( ctx, order ) => order.Total >= 100, discount => discount
        .Pipe( ( ctx, order ) => order with { Total = order.Total * 0.9m } )
    )
    .Call( ( ctx, order ) => Console.WriteLine( $"Order {order.Id}: {order.Total}" ) )
    .Build();

app.MapPost( "/orders", async ( PlaceOrder request, CancellationToken cancellation ) =>
{
    var context = new PipelineContext( cancellation );
    var order = await placeOrder( context, request );

    context.ThrowIfError();

    return Results.Ok( order );
} );

app.Run();
```

Read the pipeline from top to bottom:

1. `Start<PlaceOrder>()` sets the input type.
2. `Pipe` transforms the value. After this step the value is an `Order`, and the compiler knows it.
3. `PipeIf` runs its child pipeline only when the condition is true. Otherwise the order passes through unchanged.
4. `Call` runs a side effect and keeps the value. Whatever it does, the next step still receives the order.
5. `Build` returns a function. You can call it as many times as you like, from any thread.

## Run It

Start the service:

```bash
dotnet run --urls http://localhost:5080
```

In another terminal, place an order that qualifies for the discount:

```bash
curl -s http://localhost:5080/orders \
  -H "Content-Type: application/json" \
  -d '{"customerId":"c-1","lines":[{"sku":"A1","quantity":2,"unitPrice":100}]}'
```

The total is 180, which is 200 less 10%:

```json
{"id":"5f0c…","customerId":"c-1","total":180.0}
```

## What the Context Does

Every run gets its own `PipelineContext`. It carries the cancellation token, and it records what happened.

A built pipeline does not throw when a step fails. It stops, returns the default value, and records the exception on the
context. That is why the endpoint calls `context.ThrowIfError()`. Try it by leaving out the lines:

```bash
curl -s -o /dev/null -w "%{http_code}\n" http://localhost:5080/orders \
  -H "Content-Type: application/json" \
  -d '{"customerId":"c-1"}'
```

The first step fails on the missing list, `ThrowIfError` throws the recorded exception, and the response is a `500`.
Part 3 turns this into a response that tells the caller what is wrong.

## Next

The pipeline lives in `Program.cs`, where nothing else can use it or test it.
[Part 2](commands.html) moves it into a command.

To read more about the steps used here, see [Statements](../syntax/statements.html) and
[Conditional Flow](../syntax/conditional-flow.html).
