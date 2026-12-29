---
title: Conditional Flow
description: "Run part of a pipeline only when a condition is true, with PipeIf and CallIf, and avoid the type-change trap."
parent: Building Pipelines
nav_order: 2
---

# Conditional Flow

`PipeIf` and `CallIf` run a child pipeline when a condition is true. The condition receives the context and the current value.

## PipeIf

When the condition is true, the value is replaced by the result of the child pipeline. When it is false, the value passes
through unchanged:

```csharp
var price = PipelineFactory
    .Start<int>()
    .PipeIf( ( ctx, total ) => total >= 100, discount => discount
        .Pipe( ( ctx, total ) => total - 10 )
    )
    .Pipe( ( ctx, total ) => $"Pay {total}" )
    .Build();

Console.WriteLine( await price( new PipelineContext(), 100 ) ); // Pay 90
Console.WriteLine( await price( new PipelineContext(), 50 ) );  // Pay 50
```

### Keep the Type the Same

The child pipeline should return the type that it received. The compiler allows another type, but then there is no valid value
when the condition is false. The pipeline fails with an `InvalidCastException`, which is recorded on the context:

```csharp
var broken = PipelineFactory
    .Start<string>()
    .PipeIf( ( ctx, arg ) => arg == "Adams", builder => builder
        .Pipe( ( ctx, arg ) => 42 )
    )
    .Build();

var context = new PipelineContext();
await broken( context, "Smith" );

Console.WriteLine( context.Exception.GetType().Name ); // InvalidCastException
```

When the two cases need different types, choose between them in one step:

```csharp
var answer = PipelineFactory
    .Start<string>()
    .Pipe( ( ctx, arg ) => arg == "Adams" ? 42 : 0 )
    .Build();

Console.WriteLine( await answer( new PipelineContext(), "Adams" ) ); // 42
Console.WriteLine( await answer( new PipelineContext(), "Smith" ) ); // 0
```

A type that derives from the input type, or one that the input type can be cast to, also works.

## CallIf

`CallIf` runs the child pipeline for its side effects. The value is kept in both cases:

```csharp
var review = PipelineFactory
    .Start<int>()
    .CallIf( ( ctx, total ) => total > 1000, builder => builder
        .Call( ( ctx, total ) => Console.WriteLine( $"Review an order of {total}" ) )
    )
    .Pipe( ( ctx, total ) => $"Accepted {total}" )
    .Build();

Console.WriteLine( await review( new PipelineContext(), 1500 ) );
```

```text title="Output"
Review an order of 1500
Accepted 1500
```

## Return Early

Combine `PipeIf` with `Cancel` to finish early with a value:

```csharp
var describe = PipelineFactory
    .Start<string>()
    .PipeIf( ( ctx, name ) => string.IsNullOrWhiteSpace( name ), builder => builder
        .Pipe( ( ctx, name ) => "nobody" )
        .Cancel()
    )
    .Pipe( ( ctx, name ) => $"Hello {name}" )
    .Build();

Console.WriteLine( await describe( new PipelineContext(), "" ) );    // nobody
Console.WriteLine( await describe( new PipelineContext(), "Ada" ) ); // Hello Ada
```

See [Cancellation](cancellation.html).

## Conditions with Commands

Pass a [command](../command-pattern.html) in place of the builder function:

```csharp
public interface IDiscountCommand : ICommandFunction<Order, Order>;

public interface INotifyCommand : ICommandProcedure<Order>;

public class CheckoutPipeline( IDiscountCommand discount, INotifyCommand notify )
{
    public FunctionAsync<Order, Order> Create()
    {
        return PipelineFactory
            .Start<Order>()
            .PipeIf( ( ctx, order ) => order.Total >= 100, discount )
            .CallIf( ( ctx, order ) => order.Total >= 1000, notify )
            .Build();
    }
}
```

## Middleware in the Child Pipeline

The hooks of the outer pipeline also surround the steps of the child. Pass `inheritMiddleware: false` to leave them out:

```csharp
var pipeline = PipelineFactory
    .Start<int>()
    .HookAsync( async ( ctx, arg, next ) =>
    {
        Console.WriteLine( $"hook: {ctx.Name}" );
        return await next( ctx, arg );
    } )
    .Pipe( ( ctx, arg ) => arg + 1, "outer" )
    .PipeIf( ( ctx, arg ) => true, inheritMiddleware: false, builder => builder
        .Pipe( ( ctx, arg ) => arg + 1, "inner" )
    )
    .Build();

Console.WriteLine( await pipeline( new PipelineContext(), 1 ) );
```

```text title="Output"
hook: outer
3
```
