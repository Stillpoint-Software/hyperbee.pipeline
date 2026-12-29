---
title: Cancellation
description: "Stop a pipeline early with Cancel, CancelWith, CancelIf, or CancelAfter, and pass a caller's cancellation token through."
parent: Building Pipelines
nav_order: 6
---

# Cancellation

A pipeline can stop for two reasons: a step decides that there is nothing more to do, or the caller gives up waiting. Both use the
context's cancellation token.

## Stop from a Step

| Method | Result of the pipeline |
| ------ | ---------------------- |
| `Cancel()` | The current value |
| `CancelWith( ( ctx, arg ) => value )` | The value that you return |
| `CancelIf( ( ctx, arg ) => condition )` | The current value, when the condition is true |

```csharp
var pipeline = PipelineFactory
    .Start<int>()
    .CancelIf( ( ctx, arg ) => arg < 0 )
    .Pipe( ( ctx, arg ) => arg * 10 )
    .Build();

Console.WriteLine( await pipeline( new PipelineContext(), 5 ) );  // 50
Console.WriteLine( await pipeline( new PipelineContext(), -5 ) ); // -5
```

Inside a step, call `context.CancelAfter()`. The current step finishes, and the ones after it do not run:

```csharp
var pipeline = PipelineFactory
    .Start<string>()
    .Pipe( ( ctx, arg ) =>
    {
        if ( arg == "stop" )
            ctx.CancelAfter();

        return $"{arg}ped";
    } )
    .Pipe( ( ctx, arg ) => $"{arg} and continued" )
    .Build();

Console.WriteLine( await pipeline( new PipelineContext(), "stop" ) ); // stopped
Console.WriteLine( await pipeline( new PipelineContext(), "step" ) ); // stepped and continued
```

## The Cancellation Value

The value of a canceled pipeline is converted to the pipeline's output type. When it cannot be converted, the pipeline returns the
default value. The original is always available on the context:

```csharp
var pipeline = PipelineFactory
    .Start<string>()
    .CancelWith( ( ctx, arg ) => "not a number" )
    .Pipe( ( ctx, arg ) => arg.Length )
    .Build();

var context = new PipelineContext();

Console.WriteLine( await pipeline( context, "" ) ); // 0
Console.WriteLine( context.CancellationValue );     // not a number
```

This lets a step hand the caller something other than the output type, such as an HTTP result. Set it with
`context.CancelAfter( value )`:

```csharp
var pipeline = PipelineFactory
    .Start<Guid>()
    .PipeAsync( async ( ctx, id ) =>
    {
        var order = await store.FindAsync( id, ctx.CancellationToken );

        if ( order is null )
            ctx.CancelAfter( Results.NotFound() );

        return order;
    } )
    .Build();
```

When the output type is `string`, almost any value converts, because every object has a text form. An HTTP result would come back as
the name of its type. Read `context.CancellationValue` in that case, or let `ToResult` do it.

The value can be set only once. A second call to `CancelAfter( value )` throws an `InvalidOperationException`, so check
`context.HasCancellationValue` first when something else might have set it.

## Cancel from Outside

Pass the caller's token when you create the context. A command does this for you when you pass the token to `ExecuteAsync`:

```csharp
using var timeout = new CancellationTokenSource( TimeSpan.FromMilliseconds( 50 ) );

var slow = PipelineFactory
    .Start<string>()
    .PipeAsync( async ( ctx, arg ) =>
    {
        await Task.Delay( 5000, ctx.CancellationToken );
        return arg;
    } )
    .Build();

var context = new PipelineContext( timeout.Token );
await slow( context, "wait" );

Console.WriteLine( context.IsCanceled );                    // True
Console.WriteLine( context.Exception is OperationCanceledException ); // True
```

The pipeline checks the token between steps. During a step, only your code can react to it, so pass `ctx.CancellationToken` to
everything that you await.

## Tell the Outcomes Apart

An error also cancels the context, because that is how the pipeline halts. Check for the error first:

| Outcome | `Success` | `IsError` | `IsCanceled` |
| ------- | --------- | --------- | ------------ |
| Every step ran | `true` | `false` | `false` |
| A step canceled the pipeline | `false` | `false` | `true` |
| Validation failed | `false` | `false` | `true` |
| A step threw an exception | `false` | `true` | `true` |
| The caller's token was canceled during a step that observes it | `false` | `true` | `true` |

`context.IsValid()` from the validation package separates a validation failure from other cancellations.

`Success` is `false` when a pipeline finishes early on purpose. If an early return is a normal outcome for your operation, test
`IsError` instead.

:::note
A context linked to a caller's token is canceled when that token is, even if the pipeline has already finished. Read the outcome
right after the run.
:::
