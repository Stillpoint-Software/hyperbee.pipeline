---
title: Building Pipelines
description: "The builder methods at a glance: Pipe, Call, PipeIf, CallIf, ForEach, Reduce, WaitAll, and Cancel, with links to each guide."
nav_order: 4
---

# Building Pipelines

You build a pipeline by chaining methods between `PipelineFactory.Start<TStart>()` and `Build()`. This page gives an overview,
and the pages in this section cover each group of methods.

```csharp
var checkout = PipelineFactory
    .Start<PlaceOrder>()                                                    // the input
    .Pipe( ( ctx, request ) => request.Lines )                              // transform
    .Call( ( ctx, lines ) => ctx.Logger?.LogInformation( "Pricing" ) )      // side effect
    .Pipe( ( ctx, lines ) => lines.Sum( x => x.Quantity * x.UnitPrice ) )   // transform
    .PipeIf( ( ctx, total ) => total >= 100, discount => discount           // conditional
        .Pipe( ( ctx, total ) => total * 0.9m )
    )
    .Build();

var request = new PlaceOrder( "c-1", [new OrderLine( "A1", 2, 100 )] );

Console.WriteLine( await checkout( new PipelineContext(), request ) == 180 ); // True
```

## Statements

A statement is one step. See [Statements](syntax/statements.html).

| Method | Description | Value |
| ------ | ----------- | ----- |
| `Pipe`, `PipeAsync` | Run a function, another pipeline, or a [command](command-pattern.html) | Replaced by the result |
| `Call`, `CallAsync` | Run a procedure or a command for its side effects | Kept |

## Flow Control

These take a builder function, and run a child pipeline:

| Method | Description | Value |
| ------ | ----------- | ----- |
| [`PipeIf`](syntax/conditional-flow.html#pipeif) | Run a child pipeline when a condition is true | Replaced when it runs |
| [`CallIf`](syntax/conditional-flow.html#callif) | Run a child pipeline when a condition is true | Kept |
| [`ForEach`](syntax/collections.html#foreach) | Run a child pipeline for each element | Kept |
| [`Reduce`](syntax/collections.html#reduce) | Run a child pipeline for each element, and combine the results | Replaced by the total |
| [`WaitAll`](syntax/parallel.html) | Run several child pipelines at the same time | Replaced by the reducer, or kept |
| [`Pipe`, `Call`](child-pipeline.html) | Run a child pipeline | Replaced, or kept |

## Cancellation

See [Cancellation](syntax/cancellation.html).

| Method | Description |
| ------ | ----------- |
| `Cancel` | Stop the pipeline, and return the current value |
| `CancelWith` | Stop the pipeline, and return a value of your own |
| `CancelIf` | Stop the pipeline when a condition is true |

## Middleware

See [Middleware](middleware.html).

| Method | Description |
| ------ | ----------- |
| `HookAsync` | Surround each step. Only available right after `Start` |
| `WrapAsync` | Surround all the steps before it |
| `UseHooks`, `UseWraps` | Apply the middleware from a provider |

## Finishing

| Method | Returns |
| ------ | ------- |
| `Build` | `FunctionAsync<TStart, TOutput>`, which returns the last value |
| `BuildAsProcedure` | `ProcedureAsync<TStart>`, which returns no value |

`PipelineFactory.Create` and `CreateProcedure` combine `Start` and `Build` in one call:

```csharp
var shout = PipelineFactory.Create<string, string>( builder =>
    builder
        .Pipe( ( ctx, arg ) => arg.ToUpper() )
        .Pipe( ( ctx, arg ) => arg + "!" )
);

Console.WriteLine( await shout( new PipelineContext(), "hey" ) ); // HEY!
```

## Pipelines Without Input

`Start()` with no type argument starts a pipeline that takes no input. Its input type is `Arg.Empty`:

```csharp
var today = PipelineFactory
    .Start()
    .Pipe( ( ctx, _ ) => DateTime.Today.DayOfWeek )
    .Build();

var day = await today( new PipelineContext() );
```

## In This Section

- [Statements](syntax/statements.html)
- [Conditional Flow](syntax/conditional-flow.html)
- [Collections](syntax/collections.html)
- [Parallel Execution](syntax/parallel.html)
- [Child Pipelines](child-pipeline.html)
- [Cancellation](syntax/cancellation.html)
- [Error Handling](syntax/error-handling.html)
- [The Context](syntax/context.html)
- [Designing Steps](syntax/designing-steps.html)
