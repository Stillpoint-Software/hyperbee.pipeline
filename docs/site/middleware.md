---
title: Middleware
description: "Add logging, transactions, retries, and other shared behavior to pipelines with hooks, wraps, and middleware providers."
nav_order: 5
---

# Middleware

Middleware is code that surrounds other code. It receives a delegate, `next`, that runs whatever it surrounds:

```cs
public delegate Task<TOutput> MiddlewareAsync<TStart, TOutput>( IPipelineContext context, TStart argument, FunctionAsync<TStart, TOutput> next );
```

It can act before and after `next`, change the argument or the result, call `next` again, or not call it at all.

## Hooks and Wraps

There are two ways to add middleware. They differ in what they surround:

| Method | Surrounds | Placed |
| ------ | --------- | ------ |
| [`HookAsync`](middleware/hooks.html) | Each step, one at a time | Right after `Start` |
| [`WrapAsync`](middleware/wraps.html) | All the steps before it, as a group | After those steps |

The same middleware shows the difference. As a hook, it runs twice for two steps:

```csharp
var hooked = PipelineFactory
    .Start<string>()
    .HookAsync( async ( ctx, arg, next ) => $"[{await next( ctx, arg )}]" )
    .Pipe( ( ctx, arg ) => arg + "1" )
    .Pipe( ( ctx, arg ) => arg + "2" )
    .Build();

Console.WriteLine( await hooked( new PipelineContext(), "" ) ); // [[1]2]
```

As a wrap, it runs once:

```csharp
var wrapped = PipelineFactory
    .Start<string>()
    .Pipe( ( ctx, arg ) => arg + "1" )
    .Pipe( ( ctx, arg ) => arg + "2" )
    .WrapAsync( async ( ctx, arg, next ) => $"[{await next( ctx, arg )}]" )
    .Build();

Console.WriteLine( await wrapped( new PipelineContext(), "" ) ); // [12]
```

## Which One to Use

| You want to | Use |
| ----------- | --- |
| Log or time each step | Hook |
| Turn an expected exception from any step into a failure | Hook |
| Log, time, or trace the whole operation | Wrap |
| Run the steps in a transaction | Wrap |
| Run the steps again when they fail | Wrap |
| Check permissions before anything runs | Wrap, with [`RequireAuth`](security/claims-checks.html) |

## Write Reusable Middleware

Put middleware in an extension method. Extend `IPipelineStartBuilder` for a hook, and `IPipelineBuilder` for a wrap. The compiler
then allows each one only where it works:

```csharp
using System.Diagnostics;

public static class TimingMiddleware
{
    public static IPipelineStartBuilder<TStart, TOutput> WithStepTiming<TStart, TOutput>(
        this IPipelineStartBuilder<TStart, TOutput> builder )
    {
        return builder.HookAsync( async ( context, argument, next ) =>
        {
            var started = Stopwatch.GetTimestamp();

            try
            {
                return await next( context, argument );
            }
            finally
            {
                // "finally" also logs when the step throws.
                context.Logger?.LogDebug( "{Step}: {Elapsed}", context.Name, Stopwatch.GetElapsedTime( started ) );
            }
        } );
    }

    public static IPipelineBuilder<TStart, TOutput> WithTiming<TStart, TOutput>(
        this IPipelineBuilder<TStart, TOutput> builder )
    {
        return builder.WrapAsync( async ( context, argument, next ) =>
        {
            var started = Stopwatch.GetTimestamp();

            try
            {
                return await next( context, argument );
            }
            finally
            {
                context.Logger?.LogInformation( "Completed in {Elapsed}", Stopwatch.GetElapsedTime( started ) );
            }
        } );
    }
}
```

```csharp
var pipeline = PipelineFactory
    .Start<string>()
    .WithStepTiming()
    .Pipe( ( ctx, arg ) => arg.Trim(), "trim" )
    .Pipe( ( ctx, arg ) => arg.ToUpper(), "upper" )
    .WithTiming()
    .Build();
```

## Share Middleware Across Pipelines

Repeating `.WithStepTiming()` and `.WithTiming()` in every pipeline is easy to get wrong. There are two ways to define the set
once:

- A [middleware provider](middleware/providers.html) applies one set of middleware to every pipeline that uses it.
- [Pipeline profiles](pipeline-profiles.html) define a set for each kind of command, and combine them.

## In This Section

- [Hooks](middleware/hooks.html)
- [Wraps](middleware/wraps.html)
- [Execution Order](middleware/ordering.html)
- [Middleware Providers](middleware/providers.html)
- [Pipeline Profiles](pipeline-profiles.html)
- [Exception Mapping](middleware/exception-handling.html)
- [Retries and Timeouts](middleware/resilience.html)
- [Transactions](middleware/transactions.html)
