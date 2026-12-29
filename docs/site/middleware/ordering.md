---
title: Execution Order
description: "The order in which hooks, wraps, claims checks, and steps run, and how to choose the order for your middleware."
parent: Middleware
nav_order: 3
---

# Execution Order

Three rules give the order of any pipeline:

1. **The last one added is the outermost.** This is true among hooks, and among wraps.
2. **Hooks run inside wraps**, wherever they are in the chain. A hook surrounds one step, and a wrap surrounds a group of them.
3. **Steps run in the order that you wrote them.**

## See It Run

```csharp
var pipeline = PipelineFactory
    .Start<string>()
    .WithHook( "hook 1" )
    .WithHook( "hook 2" )
    .Call( ( ctx, arg ) => Console.WriteLine( "        step A" ) )
    .Call( ( ctx, arg ) => Console.WriteLine( "        step B" ) )
    .WithWrap( "wrap 1" )
    .WithWrap( "wrap 2" )
    .Build();

await pipeline( new PipelineContext(), "" );

public static class TracingMiddleware
{
    public static IPipelineStartBuilder<TStart, TOutput> WithHook<TStart, TOutput>(
        this IPipelineStartBuilder<TStart, TOutput> builder, string name )
    {
        return builder.HookAsync( async ( context, argument, next ) =>
        {
            Console.WriteLine( $"    {name}" );
            return await next( context, argument );
        } );
    }

    public static IPipelineBuilder<TStart, TOutput> WithWrap<TStart, TOutput>(
        this IPipelineBuilder<TStart, TOutput> builder, string name )
    {
        return builder.WrapAsync( async ( context, argument, next ) =>
        {
            Console.WriteLine( name );
            return await next( context, argument );
        } );
    }
}
```

```text title="Output"
wrap 2
wrap 1
    hook 2
    hook 1
        step A
    hook 2
    hook 1
        step B
```

## Choose an Order for Wraps

Read a chain of wraps from bottom to top. A common order, from the outside in, is:

| Position | Wrap | Because |
| -------- | ---- | ------- |
| Outermost | Claims check | A denied call must not open a transaction or read a cache |
| | Tracing and timing | It should cover the retries |
| | Retry | Each attempt needs a new transaction |
| Innermost | Transaction | It should hold locks for the shortest time |

In code, the outermost wrap is the last one:

```text
.Start<PlaceOrder>()
.WithStepLogging()          hook, around each step
.PipeAsync( SaveAsync )
.WithTransaction( ... )     innermost
.WithRetry( 3 )
.WithTelemetry()
.RequireAuth( ... )         outermost, runs first
.Build()
```

## Order Across Profiles

[Pipeline profiles](../pipeline-profiles.html) follow the same rules, with one addition. The factory calls the profiles in three
passes: every `OnStart`, then every `OnBuild`, then every `OnAuthorize`. The last profile is the outermost in each pass, and
the checks in `OnAuthorize` surround the wraps of every profile.
