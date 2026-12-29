---
title: Wraps
description: "Surround a group of steps with WrapAsync to add transactions, retries, timing, or checks around them."
parent: Middleware
nav_order: 2
---

# Wraps

A wrap surrounds all the steps before it, as one group. Add it with `WrapAsync`, after those steps:

```csharp
var pipeline = PipelineFactory
    .Start<string>()
    .Pipe( ( ctx, arg ) => arg + "1" )
    .Pipe( ( ctx, arg ) => arg + "2" )
    .WrapAsync( async ( ctx, arg, next ) => $"{{{await next( ctx, arg )}}}" )
    .Pipe( ( ctx, arg ) => arg + "3" )
    .Build();

Console.WriteLine( await pipeline( new PipelineContext(), "" ) ); // {12}3
```

The step that adds `3` comes after the wrap, so it runs outside. Add a wrap as the last call before `Build` to surround
the whole pipeline.

## The Types Match the Pipeline

A wrap is typed. Its argument is the input of the pipeline, and its result is the output of the step before it:

```csharp
var pipeline = PipelineFactory
    .Start<string>()
    .Pipe( ( ctx, arg ) => arg.Length )
    .WrapAsync( async ( ctx, text, next ) =>     // text is a string
    {
        var length = await next( ctx, text );    // length is an int
        return length * 2;
    } )
    .Build();

Console.WriteLine( await pipeline( new PipelineContext(), "four" ) ); // 8
```

An extension method can therefore ask for the types that it needs:

```csharp
public static class OrderWraps
{
    public static IPipelineBuilder<PlaceOrder, TOutput> WithCustomerScope<TOutput>(
        this IPipelineBuilder<PlaceOrder, TOutput> builder )
    {
        return builder.WrapAsync( async ( context, request, next ) =>
        {
            using var scope = context.Logger?.BeginScope( "Customer {CustomerId}", request.CustomerId );
            return await next( context, request );
        } );
    }
}
```

## Skip the Steps

A wrap that does not call `next` replaces the steps with its own result:

```csharp
var pipeline = PipelineFactory
    .Start<int>()
    .Call( ( ctx, arg ) => Console.WriteLine( "Working" ) )
    .Pipe( ( ctx, arg ) => $"computed {arg}" )
    .WrapAsync( async ( ctx, arg, next ) => arg == 0 ? "skipped" : await next( ctx, arg ) )
    .Build();

Console.WriteLine( await pipeline( new PipelineContext(), 0 ) ); // skipped
```

:::caution
A wrap that skips the steps also skips everything inside them, including validation and claims checks. See
[Claims Checks](../security/claims-checks.html) for how to run a check first.
:::

## Look at the Outcome

After `next` returns, check the context before you act on success. A canceled step, a failed validation, and an error in a composed
command do not throw through a wrap:

| What happened inside | The wrap sees |
| -------------------- | ------------- |
| A step threw | The exception, thrown from `next` |
| A composed command or pipeline failed | A normal return, with `context.IsError` |
| Validation failed, or a step canceled | A normal return, with `context.IsCanceled` |
| Everything ran | A normal return, with `context.Success` |

When the steps were canceled partway, `next` returns the default value and not the cancellation value. The boundary restores the
cancellation value later, so do not replace a `null` result with something else without checking the context.

## Name a Wrap

The second argument names the wrap. Inside it, `context.Name` returns that name. The default is the name of the method that adds the wrap,
such as `WithLogging`.

```csharp
var pipeline = PipelineFactory
    .Start<string>()
    .Pipe( ( ctx, arg ) => arg.ToUpper() )
    .WrapAsync( async ( ctx, arg, next ) =>
    {
        Console.WriteLine( $"begin {ctx.Name}" );
        var result = await next( ctx, arg );
        Console.WriteLine( $"end {ctx.Name}" );
        return result;
    }, "import" )
    .Build();

await pipeline( new PipelineContext(), "x" );
```

```text title="Output"
begin import
end import
```
