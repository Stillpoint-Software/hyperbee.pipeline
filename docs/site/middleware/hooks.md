---
title: Hooks
description: "Surround every step of a pipeline with HookAsync, and see which steps a hook covers."
parent: Middleware
nav_order: 1
---

# Hooks

A hook surrounds each step of a pipeline. Add it with `HookAsync`, right after `Start`:

```csharp
var pipeline = PipelineFactory
    .Start<string>()
    .HookAsync( async ( ctx, arg, next ) =>
    {
        Console.WriteLine( $"begin {ctx.Name}" );
        var result = await next( ctx, arg );
        Console.WriteLine( $"end {ctx.Name} = {result}" );

        return result;
    } )
    .Pipe( ( ctx, arg ) => $"hello {arg}", "greet" )
    .Pipe( ( ctx, arg ) => $"{arg}!", "shout" )
    .Build();

await pipeline( new PipelineContext(), "hook" );
```

```text title="Output"
begin greet
end greet = hello hook
begin shout
end shout = hello hook!
```

`HookAsync` is available only on `IPipelineStartBuilder`, so the compiler rejects a hook after the first step. This is on purpose:
a hook covers all the steps, never some of them.

## The Types Are Object

One hook surrounds steps with different types, so its argument and result are `object`:

```cs
public static IPipelineStartBuilder<TStart, TOutput> HookAsync<TStart, TOutput>(
        this IPipelineStartBuilder<TStart, TOutput> parent,
        MiddlewareAsync<object, object> functionMiddleware
    )
```

If a hook changes a value, it must keep the type that the step expects. Returning another type, or `null` for a step that returns a
value type such as `int`, fails when the pipeline runs.

## What a Hook Covers

| Step | The hook runs |
| ---- | ------------- |
| `Pipe`, `PipeAsync`, `Call`, `CallAsync` with a function | Around the step |
| A built pipeline or a command | Once, around the whole child |
| An inline child: `Pipe`, `Call`, `PipeIf`, `CallIf`, `ForEach`, `Reduce` | Around each step of the child, for each element |
| `WaitAll` | Around each branch, and around each step inside the branches |
| `Cancel`, `CancelIf`, `CancelWith`, `ValidateAsync` | Around the step, because these are ordinary steps |

Pass `inheritMiddleware: false` to an inline child to leave its steps out. See
[Child Pipelines](../child-pipeline.html#middleware).

## Look at the Outcome

An exception from the step passes through the hook. An error or a cancellation inside a composed command does not, because the
command records it on the context. A hook that reports failures should look for both:

```csharp
public static class FailureLogging
{
    public static IPipelineStartBuilder<TStart, TOutput> WithFailureLogging<TStart, TOutput>(
        this IPipelineStartBuilder<TStart, TOutput> builder )
    {
        return builder.HookAsync( async ( context, argument, next ) =>
        {
            try
            {
                var result = await next( context, argument );

                if ( context.IsError )
                    context.Logger?.LogWarning( context.Exception, "{Step} recorded an error", context.Name );

                return result;
            }
            catch ( Exception exception )
            {
                context.Logger?.LogWarning( exception, "{Step} failed", context.Name );
                throw;
            }
        } );
    }
}
```

## Several Hooks

Each hook surrounds the ones added before it, so the last one is the outermost. See [Execution Order](ordering.html).
`HookAsync` also accepts a list of hooks, and applies them in order.
