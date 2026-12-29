---
title: Child Pipelines
description: "Reuse a pipeline as a step in another pipeline, build one inline, and choose whether middleware is inherited."
parent: Building Pipelines
nav_order: 5
---

# Child Pipelines

A built pipeline has the same signature as a step, so it can be a step in another pipeline.

## Use a Built Pipeline as a Step

```csharp
var shout = PipelineFactory
    .Start<string>()
    .Pipe( ( ctx, arg ) => arg.ToUpper() )
    .Pipe( ( ctx, arg ) => $"{arg}!" )
    .Build();

var greet = PipelineFactory
    .Start<string>()
    .Pipe( ( ctx, name ) => $"hello {name}" )
    .PipeAsync( shout )
    .Build();

Console.WriteLine( await greet( new PipelineContext(), "you" ) ); // HELLO YOU!
```

The output type of the outer pipeline at that point must match the input type of the child. Use `CallAsync` to run a pipeline
that was finished with `BuildAsProcedure`.

Both pipelines run on the same context. The child sees the same items, services, and cancellation token. If the child cancels or
fails, the outer pipeline stops too.

## Build a Child Inline

`Pipe` and `Call` also accept a builder function. Use it to group steps:

```csharp
var pipeline = PipelineFactory
    .Start<string>()
    .Pipe( ( ctx, arg ) => arg + "1" )
    .Call( builder => builder
        .Pipe( ( ctx, arg ) => arg + "2" )
        .Call( ( ctx, arg ) => Console.WriteLine( $"inside: {arg}" ) )
    )
    .Pipe( ( ctx, arg ) => arg + "3" )
    .Build();

Console.WriteLine( await pipeline( new PipelineContext(), "" ) );
```

```text title="Output"
inside: 12
13
```

The child inside `Call` changes its own value, and the outer pipeline continues with the value from before.

One reason to group steps is to wrap only some of them. A [wrap](middleware/wraps.html) surrounds the steps before it in its own
pipeline, so a wrap in a child leaves the steps of the outer pipeline alone:

```csharp
var pipeline = PipelineFactory
    .Start<string>()
    .Pipe( ( ctx, arg ) => arg + "1" )
    .Pipe( builder => builder
        .Pipe( ( ctx, arg ) => arg + "2" )
        .WrapAsync( async ( ctx, arg, next ) => $"{{{await next( ctx, arg )}}}" )
    )
    .Pipe( ( ctx, arg ) => arg + "3" )
    .Build();

Console.WriteLine( await pipeline( new PipelineContext(), "" ) ); // {12}3
```

## Middleware

The two forms treat hooks differently:

| Child | Hooks of the outer pipeline |
| ----- | --------------------------- |
| Built separately, and passed to `PipeAsync` | Surround the child as one step |
| Built inline | Surround each step of the child |

Pass `inheritMiddleware: false` to an inline child to run it without them:

```csharp
var pipeline = PipelineFactory
    .Start<int>()
    .HookAsync( async ( ctx, arg, next ) =>
    {
        Console.WriteLine( $"hook: {ctx.Name}" );
        return await next( ctx, arg );
    } )
    .Pipe( inheritMiddleware: true, builder => builder.Pipe( ( ctx, arg ) => arg + 1, "with" ) )
    .Pipe( inheritMiddleware: false, builder => builder.Pipe( ( ctx, arg ) => arg + 1, "without" ) )
    .Build();

Console.WriteLine( await pipeline( new PipelineContext(), 1 ) );
```

```text title="Output"
hook: with
3
```

## Composing Commands

A [command](command-pattern.html) wraps a pipeline in an injectable class, and can be used as a step in the same way.
See [Composing Commands](commands/composing.html).
