---
title: Parallel Execution
description: "Run child pipelines at the same time with WaitAll, combine their results, and handle errors in each branch."
parent: Building Pipelines
nav_order: 4
---

# Parallel Execution

`WaitAll` runs several child pipelines, called branches, at the same time and waits for all of them. Each branch receives the
current value.

## Combine the Results

The reducer receives the context, the value that the branches received, and one `WaitAllResult` per branch in the order that you
created them:

```csharp
var quote = PipelineFactory
    .Start<decimal>()
    .WaitAll( builders => builders.Create(
            builder => builder.PipeAsync( GetTaxAsync ),
            builder => builder.PipeAsync( GetShippingAsync )
        ),
        reducer: ( ctx, price, results ) =>
        {
            var tax = (decimal) results[0].Result;
            var shipping = (decimal) results[1].Result;

            return price + tax + shipping;
        }
    )
    .Build();

Console.WriteLine( await quote( new PipelineContext(), 100m ) == 125m ); // True

static async Task<decimal> GetTaxAsync( IPipelineContext context, decimal price )
{
    await Task.Delay( 10, context.CancellationToken );
    return price * 0.2m;
}

static async Task<decimal> GetShippingAsync( IPipelineContext context, decimal price )
{
    await Task.Delay( 10, context.CancellationToken );
    return 5m;
}
```

`Result` is an `object`, because each branch can return a different type.

## Run Side Effects

Leave out the reducer to keep the current value:

```csharp
var publish = PipelineFactory
    .Start<string>()
    .WaitAll( builders => builders.Create(
        builder => builder.CallAsync( async ( ctx, message ) => await Task.Delay( 10, ctx.CancellationToken ) ),
        builder => builder.CallAsync( async ( ctx, message ) => await Task.Delay( 10, ctx.CancellationToken ) )
    ) )
    .Pipe( ( ctx, message ) => $"Published {message}" )
    .Build();

Console.WriteLine( await publish( new PipelineContext(), "news" ) ); // Published news
```

## Each Branch Has Its Own Context

A branch runs on a copy of the context. Know which parts are shared:

| Shared with the outer pipeline | Separate in each branch |
| ------------------------------ | ----------------------- |
| `Items`, including validation failures | `Exception` and `IsError` |
| `ServiceProvider` and `Logger` | `CancelAfter` and `CancellationValue` |
| Cancellation of the outer token, which reaches every branch | `Name` and `Id` |

When a branch cancels, only that branch stops. When the caller cancels the outer pipeline, every branch is canceled.

`Items` is safe to use from several branches at once. The objects that you put in it are yours to protect.

## Handle Errors in a Branch

What happens to an error depends on where it is thrown.

**An exception from a step in the branch** ends `WaitAll`. Branches that are already running finish, the reducer does not run, and the outer
pipeline halts with the exception.

**An error in a built pipeline or a command** is caught at that pipeline's own boundary, as always. It is recorded on the context
of the branch, and the outer pipeline does not see it. The reducer decides what to do with it:

```csharp
var fails = PipelineFactory
    .Start<int>()
    .Call( ( ctx, arg ) => throw new InvalidOperationException( "No stock" ) )
    .Build();

var pipeline = PipelineFactory
    .Start<int>()
    .WaitAll( builders => builders.Create(
            builder => builder.PipeAsync( fails ),
            builder => builder.Pipe( ( ctx, arg ) => arg + 1 )
        ),
        reducer: ( ctx, arg, results ) =>
        {
            foreach ( var result in results )
                result.Context.ThrowIfError();

            return arg;
        }
    )
    .Build();

var context = new PipelineContext();
await pipeline( context, 1 );

Console.WriteLine( context.Exception.Message ); // No stock
```

Without the call to `ThrowIfError`, the outer pipeline would continue and report success.

### Pass On Cancellation Too

A branch can also be canceled, for example by a claims check in a command. This helper passes on both:

```csharp
public static class WaitAllResultExtensions
{
    public static void ThrowOrCancel( this WaitAllResult[] results, IPipelineContext context )
    {
        foreach ( var result in results )
        {
            result.Context.ThrowIfError();

            if ( !result.Context.IsCanceled || context.IsCanceled )
                continue;

            // Keep the value, such as a 401 or 403 result.
            if ( result.Context.HasCancellationValue )
                context.CancelAfter( result.Context.CancellationValue );
            else
                context.CancelAfter();
        }
    }
}
```

:::caution
Use it whenever a branch runs a command that validates input or checks claims, and whenever the outer pipeline is inside a
transaction. The outer context still reports success when only a branch failed.
:::

## Limits

- As many branches run at once as the machine has processors. With more branches than that, some wait.
- Hooks are inherited, and also surround each branch as a whole. During that outer call `context.Name` is `null`. Pass
  `inheritMiddleware: false` to run the branches without them.
- Services that do not support parallel use, such as an Entity Framework `DbContext`, must not be shared by branches.
