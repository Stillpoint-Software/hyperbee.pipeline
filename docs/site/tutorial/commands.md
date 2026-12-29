---
title: "2. Create Commands"
description: "Part 2 of the tutorial: move the pipeline into an injectable command, register it by scanning, and add a second command."
parent: "Tutorial: Order Service"
nav_order: 2
---

# 2. Create Commands

A command is a class around one pipeline. It takes its dependencies in its constructor, and other code injects it through an
interface. In this part you create a command for each operation of the service.

## Add a Store

The commands need somewhere to keep orders. An in-memory store is enough for the tutorial:

```csharp title="Orders/OrderStore.cs"
using System.Collections.Concurrent;

namespace OrderService.Orders;

public interface IOrderStore
{
    Task SaveAsync( Order order, CancellationToken cancellation );
    Task<Order?> FindAsync( Guid id, CancellationToken cancellation );
}

public class InMemoryOrderStore : IOrderStore
{
    private readonly ConcurrentDictionary<Guid, Order> _orders = new();

    public Task SaveAsync( Order order, CancellationToken cancellation )
    {
        _orders[order.Id] = order;
        return Task.CompletedTask;
    }

    public Task<Order?> FindAsync( Guid id, CancellationToken cancellation )
    {
        return Task.FromResult( _orders.GetValueOrDefault( id ) );
    }
}
```

## Write the First Command

Define an interface that extends `ICommandFunction<TStart, TOutput>`, and a class that extends
`CommandFunction<TStart, TOutput>`. The class builds its pipeline in `CreatePipeline`:

```csharp title="Orders/PlaceOrderCommand.cs"
using Hyperbee.Pipeline;
using Hyperbee.Pipeline.Commands;
using Hyperbee.Pipeline.Context;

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

The steps are now methods. `CreatePipeline` reads as a summary of the operation, and each step has a name that shows up in
logs and traces later on.

The command builds its pipeline once, on first use, and reuses it for every call to that instance.

## Write the Second Command

Reading an order is another command. It takes a small request type instead of a bare `Guid`, so that the type says what the
operation is:

```csharp title="Orders/GetOrderCommand.cs"
using Hyperbee.Pipeline;
using Hyperbee.Pipeline.Commands;
using Hyperbee.Pipeline.Context;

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
        return await store.FindAsync( request.Id, context.CancellationToken );
    }
}
```

## Register the Services

Replace `Program.cs`:

```csharp title="Program.cs"
using Hyperbee.Pipeline;
using OrderService.Orders;

var builder = WebApplication.CreateBuilder( args );

builder.Services.AddSingleton<IOrderStore, InMemoryOrderStore>();

builder.Services.AddPipeline( includeAllServices: true );
builder.Services.AddPipelineCommands();

var app = builder.Build();

app.MapPost( "/orders", async ( PlaceOrder request, IPlaceOrderCommand command, CancellationToken cancellation ) =>
{
    var (context, order) = await command.ExecuteAsync( request, cancellation );

    context.ThrowIfError();

    return Results.Created( $"/orders/{order.Id}", order );
} );

app.MapGet( "/orders/{id:guid}", async ( Guid id, IGetOrderCommand command, CancellationToken cancellation ) =>
{
    var (context, order) = await command.ExecuteAsync( new GetOrder( id ), cancellation );

    context.ThrowIfError();

    return order is null ? Results.NotFound() : Results.Ok( order );
} );

app.Run();
```

- `AddPipeline( includeAllServices: true )` registers the factory that creates contexts. Middleware can then resolve any of
  the application's services from the context.
- `AddPipelineCommands()` scans the calling assembly and registers each public command under its interfaces.

`ExecuteAsync` returns a `CommandResult<Order>`, which deconstructs into the context and the result.

## Run It

Start the service again, place an order, and read it back with the `id` from the response:

```bash
curl -s http://localhost:5080/orders \
  -H "Content-Type: application/json" \
  -d '{"customerId":"c-1","lines":[{"sku":"A1","quantity":2,"unitPrice":100}]}'

curl -s http://localhost:5080/orders/<id>
```

## Next

Each endpoint repeats the same checks on the context, and bad input is still a `500`.
[Part 3](validation.html) solves both.

To read more, see [Commands](../command-pattern.html) and [Dependency Injection](../dependency-injection.html).
