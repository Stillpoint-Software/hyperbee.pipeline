---
title: Error Handling
description: "How a pipeline records exceptions, halts, and reports the outcome, and how to rethrow, recover, or change that behavior."
parent: Building Pipelines
nav_order: 7
---

# Error Handling

## The Boundary Records the Exception

The function that `Build` returns catches exceptions. It records the exception on the context, and returns the default value:

```csharp
var divide = PipelineFactory
    .Start<int>()
    .Pipe( ( ctx, arg ) => 100 / arg )
    .Pipe( ( ctx, arg ) => $"Result {arg}" )
    .Build();

var context = new PipelineContext();
var result = await divide( context, 0 );

Console.WriteLine( result is null );                   // True
Console.WriteLine( context.IsError );                  // True
Console.WriteLine( context.Exception.GetType().Name ); // DivideByZeroException
```

This keeps the outcome in one place. The caller decides whether a failure becomes an HTTP response, a log entry, or an exception.

## Steps After an Error Do Not Run

An exception skips the rest of its own pipeline. When a child pipeline or a command fails, the outer pipeline halts too, so that
no step works with a missing value:

```csharp
var fails = PipelineFactory
    .Start<string>()
    .Call( ( ctx, arg ) => throw new InvalidOperationException( "Broken" ) )
    .Build();

var pipeline = PipelineFactory
    .Start<string>()
    .PipeAsync( fails )
    .Call( ( ctx, arg ) => Console.WriteLine( "Never reached" ) )
    .Build();

var context = new PipelineContext();
await pipeline( context, "input" );

Console.WriteLine( context.Exception.Message );
```

```text title="Output"
Broken
```

The branches of `WaitAll` are the exception to this rule. See [Parallel Execution](parallel.html#handle-errors-in-a-branch).

## Find the Step that Failed

`context.FailedStep` names the step that threw, after the names of the commands and wraps around it:

```csharp
var pipeline = PipelineFactory
    .Start<string>()
    .Pipe( ( ctx, arg ) => arg.Trim() )
    .Pipe( ( ctx, arg ) => int.Parse( arg ), "parse" )
    .WrapAsync( async ( ctx, arg, next ) => await next( ctx, arg ), "import" )
    .Build();

var context = new PipelineContext();
await pipeline( context, "abc" );

Console.WriteLine( context.FailedStep ); // import > parse
```

A failure in a branch of `WaitAll` is on the [context of the branch](parallel.html#handle-errors-in-a-branch), and so is its `FailedStep`.

## Rethrow at the Edge

Call `ThrowIfError` when the caller expects exceptions. It rethrows the original exception with its stack trace, and does nothing
when there is none:

```csharp
var fails = PipelineFactory
    .Start<string>()
    .Call( ( ctx, arg ) => throw new InvalidOperationException( "Broken" ) )
    .Build();

var context = new PipelineContext();
await fails( context, "input" );

try
{
    context.ThrowIfError();
}
catch ( InvalidOperationException exception )
{
    Console.WriteLine( exception.Message ); // Broken
}
```

A validation failure is not an exception. Call `context.ThrowIfInvalid()` as well to surface those. See
[Failures](../validation/failures.html#surface-failures-outside-http).

To make a single run throw, clone the context with `throws: true`:

```csharp
var fails = PipelineFactory
    .Start<string>()
    .Call( ( ctx, arg ) => throw new InvalidOperationException( "Broken" ) )
    .Build();

var context = new PipelineContext().Clone( throws: true );

try
{
    await fails( context, "input" );
}
catch ( InvalidOperationException exception )
{
    Console.WriteLine( $"Thrown: {exception.Message}" ); // Thrown: Broken
}
```

## Recover from an Error

Catch the exceptions that you expect inside the step, where you know what to do about them:

```csharp
var parse = PipelineFactory
    .Start<string>()
    .Pipe( ( ctx, arg ) =>
    {
        try
        {
            return int.Parse( arg );
        }
        catch ( FormatException )
        {
            return 0;
        }
    } )
    .Build();

Console.WriteLine( await parse( new PipelineContext(), "x" ) ); // 0
```

To treat an exception in many pipelines the same way, use middleware:

- Map expected exceptions to validation failures with [`WithExceptionHandling`](../middleware/exception-handling.html).
- Try again with a [retry wrap](../middleware/resilience.html).

## Continue After an Error

With `HaltOnError` set to `false`, the outer pipeline continues when a child pipeline or command fails. The next step receives the
default value. The exception is still recorded:

```csharp
var fails = PipelineFactory
    .Start<string>()
    .Call( ( ctx, arg ) => throw new InvalidOperationException( "Broken" ) )
    .Build();

var pipeline = PipelineFactory
    .Start<string>()
    .PipeAsync( fails )
    .Pipe( ( ctx, arg ) => arg ?? "fallback" )
    .Build();

var context = new PipelineContext { HaltOnError = false };

Console.WriteLine( await pipeline( context, "input" ) ); // fallback
Console.WriteLine( context.IsError );                    // True
```

Set it for the whole application when you register pipelines:

```csharp
services.AddPipeline( includeAllServices: true, configure: options => options.HaltOnError = false );
```

:::caution
This exists for code that was written before pipelines halted on errors. With it, every step after a child pipeline must be ready
for a missing value.
:::
