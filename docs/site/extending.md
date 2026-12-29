---
title: Extending Pipelines
description: "Add your own steps and middleware with extension methods, so that they read like the built-in ones."
nav_order: 14
---

# Extending Pipelines

Extend the library with extension methods. Your steps then chain like the built-in ones, and the compiler checks their types:

```csharp
public static class TextSteps
{
    public static IPipelineBuilder<TStart, string> Trim<TStart>( this IPipelineBuilder<TStart, string> builder )
    {
        return builder.Pipe( ( ctx, text ) => text.Trim(), nameof( Trim ) );
    }
}
```

```csharp
var pipeline = PipelineFactory
    .Start<string>()
    .Trim()
    .Pipe( ( ctx, text ) => $"[{text}]" )
    .Build();

Console.WriteLine( await pipeline( new PipelineContext(), "  hello  " ) ); // [hello]
```

Pass a name to the step, as here. Logs and traces then show `Trim`, and not a name that the compiler made up.

## Choose the Signature

The builder type decides where your method can be used:

| To write | Extend | Return |
| -------- | ------ | ------ |
| A step for any value | `IPipelineBuilder<TStart, TOutput>` | The same type |
| A step for one type of value | `IPipelineBuilder<TStart, Order>` | The same type |
| A step that changes the type | `IPipelineBuilder<TStart, Order>` | `IPipelineBuilder<TStart, Receipt>` |
| A hook | `IPipelineStartBuilder<TStart, TOutput>` | The same type |
| A wrap | `IPipelineBuilder<TStart, TOutput>` | The same type |

Always leave `TStart` open. Your method then fits any pipeline, whatever its input is.

A hook must return `IPipelineStartBuilder`. If it returns `IPipelineBuilder`, no other hook can follow it.

## A Step with a Constraint

A constraint lets one step work for every type that has what it needs:

```csharp
public interface IHasTotal
{
    decimal Total { get; }
}

public record Invoice( string Number, decimal Total ) : IHasTotal;

public static class LimitSteps
{
    public static IPipelineBuilder<TStart, TOutput> CancelOver<TStart, TOutput>(
        this IPipelineBuilder<TStart, TOutput> builder, decimal limit )
        where TOutput : IHasTotal
    {
        return builder.CancelIf( ( ctx, value ) => value.Total > limit );
    }
}
```

```csharp
var pipeline = PipelineFactory
    .Start<Invoice>()
    .CancelOver( 1000 )
    .Call( ( ctx, invoice ) => Console.WriteLine( $"Paying {invoice.Number}" ) )
    .Build();

await pipeline( new PipelineContext(), new Invoice( "A-1", 250 ) );
await pipeline( new PipelineContext(), new Invoice( "A-2", 5000 ) );
```

```text title="Output"
Paying A-1
```

## A Group of Steps

An extension method can add several steps. Give the group a name that says what it achieves:

```csharp
using Hyperbee.Pipeline.Validation;

public static class OrderSteps
{
    public static IPipelineBuilder<TStart, PlaceOrder> CheckOrder<TStart>( this IPipelineBuilder<TStart, PlaceOrder> builder )
    {
        return builder
            .ValidateAsync()
            .Call( ( ctx, request ) =>
            {
                if ( request.Lines.Count > 100 )
                    ctx.FailAfter( "An order can have at most 100 lines.", nameof( request.Lines ) );
            }, nameof( CheckOrder ) );
    }
}
```

## Where to Put What

| You want to | Use |
| ----------- | --- |
| Reuse a step or a few | An extension method |
| Reuse a whole operation, with its own services | A [command](command-pattern.html) |
| Change how steps run | A [hook or a wrap](middleware.html) |
| Give the same middleware to many commands | A [profile](pipeline-profiles.html) |

There is no need for a class of your own that builds or binds steps. The binders inside the library are not public, and a wrap can do what
they do: run the steps before it, skip them, or run them again.

## In This Section

- [Advanced Patterns](advanced-patterns.html): retries, fallbacks, undoing completed work, and pipelines that are built at run time.
- [Conventions](conventions.html): how types flow through a pipeline, and how the library is organized inside.
