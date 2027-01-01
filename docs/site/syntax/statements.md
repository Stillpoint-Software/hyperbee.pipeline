---
title: Statements
description: "Use Pipe, PipeAsync, Call, and CallAsync to add steps, write steps as methods, and name them for middleware."
parent: Building Pipelines
nav_order: 1
---

# Statements

A statement is one step of a pipeline. Every step receives the context and the current value.

## Pipe

`Pipe` runs a function and passes its result on. The result can have a different type:

```csharp
var parse = PipelineFactory
    .Start<string>()
    .Pipe( ( ctx, arg ) => int.Parse( arg ) )
    .Pipe( ( ctx, arg ) => arg * 2 )
    .Build();

Console.WriteLine( await parse( new PipelineContext(), "21" ) ); // 42
```

`PipeAsync` does the same with a function that returns a task:

```csharp
var load = PipelineFactory
    .Start<Guid>()
    .PipeAsync( async ( ctx, id ) => await store.FindAsync( id, ctx.CancellationToken ) )
    .Build();
```

## Call

`Call` runs a procedure and keeps the value. Use it for side effects such as saving, sending, or logging:

```csharp
var save = PipelineFactory
    .Start<Order>()
    .CallAsync( async ( ctx, order ) => await store.SaveAsync( order, ctx.CancellationToken ) )
    .Call( ( ctx, order ) => ctx.Logger?.LogInformation( "Saved {OrderId}", order.Id ) )
    .Pipe( ( ctx, order ) => order.Id )
    .Build();
```

`Call` keeps the reference, not a copy. If the value is a mutable object and a `Call` step changes it, later steps see the change.

:::caution
Use `CallAsync` for async work. An `async` lambda passed to `Call` compiles as `async void`: the pipeline does not wait for it,
and an exception in it can end the process.
:::

## Write Steps as Methods

A step can be any method with a matching signature. This keeps the pipeline readable when the steps are more than a line:

```csharp
public class InvoiceService( IOrderStore store )
{
    public FunctionAsync<Guid, string> CreatePipeline()
    {
        return PipelineFactory
            .Start<Guid>()
            .PipeAsync( LoadOrderAsync )
            .Pipe( FormatInvoice )
            .Build();
    }

    private async Task<Order> LoadOrderAsync( IPipelineContext context, Guid id )
    {
        return await store.FindAsync( id, context.CancellationToken );
    }

    private static string FormatInvoice( IPipelineContext context, Order order )
    {
        return $"Invoice for order {order.Id}: {order.Total}";
    }
}
```

These are the signatures that each method accepts:

| Method | Signature |
| ------ | --------- |
| `Pipe` | `TNext Step( IPipelineContext context, TOutput argument )` |
| `PipeAsync` | `Task<TNext> Step( IPipelineContext context, TOutput argument )` |
| `Call` | `void Step( IPipelineContext context, TOutput argument )` |
| `CallAsync` | `Task Step( IPipelineContext context, TOutput argument )` |

See [Designing Steps](designing-steps.html) for how much to put in one step.

## Name a Step

Middleware can read the name of the current step from `context.Name`. By default, it is one of these:

| The step is | Its name is |
| ----------- | ----------- |
| A method | The name of the method |
| A lambda | Its source text, shortened to one line of 60 characters |
| A [command](../command-pattern.html) | The class of the command |

A name of your own is easier to read, and does not change when you edit the lambda. Give one to the steps that you log or trace:

```csharp
var pipeline = PipelineFactory
    .Start<int>()
    .HookAsync( async ( ctx, arg, next ) =>
    {
        Console.WriteLine( ctx.Name );
        return await next( ctx, arg );
    } )
    .Pipe( ( ctx, arg ) => arg + 1, "add-one" )
    .Pipe( ( ctx, arg ) => arg * 2, "double" )
    .Build();

await pipeline( new PipelineContext(), 1 );
```

```text title="Output"
add-one
double
```

The overload with a configure action does the same with more control. It runs before the step, each time:

```csharp
var pipeline = PipelineFactory
    .Start<int>()
    .Pipe( ( ctx, arg ) => arg + 1, ctx => ctx.Name = "add-one" )
    .Build();
```

## Procedures

When a pipeline has no result, finish it with `BuildAsProcedure`:

```csharp
var notify = PipelineFactory
    .Start<string>()
    .Call( ( ctx, name ) => Console.WriteLine( $"Notified {name}" ) )
    .BuildAsProcedure();

await notify( new PipelineContext(), "Ada" );
Console.WriteLine( "done" );
```

```text title="Output"
Notified Ada
done
```
