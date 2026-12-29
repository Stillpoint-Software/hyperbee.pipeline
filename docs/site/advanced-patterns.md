---
title: Advanced Patterns
description: "Recipes for retries, fallbacks, undoing completed steps, bounded parallelism, and pipelines built at run time."
parent: Extending Pipelines
nav_order: 1
---

# Advanced Patterns

Each recipe on this page stands alone. Copy the one you need.

## Custom Retry Wrap

A wrap can call `next` more than once. Each call runs all the steps before the wrap again:

```csharp
public static class RetryExtensions
{
    public static IPipelineBuilder<TStart, TOutput> WithRetry<TStart, TOutput>(
        this IPipelineBuilder<TStart, TOutput> builder, int maxAttempts = 3 )
    {
        return builder.WrapAsync( async ( context, argument, next ) =>
        {
            for ( var attempt = 1; ; attempt++ )
            {
                try
                {
                    return await next( context, argument );
                }
                catch ( HttpRequestException ) when ( attempt < maxAttempts )
                {
                    context.Logger?.LogWarning( "Attempt {Attempt} failed", attempt );
                }
            }
        } );
    }
}
```

```csharp
var attempts = 0;

var pipeline = PipelineFactory
    .Start<string>()
    .Pipe( ( ctx, name ) => ++attempts < 3 ? throw new HttpRequestException() : $"Hello {name}" )
    .WithRetry()
    .Build();

Console.WriteLine( await pipeline( new PipelineContext(), "Ada" ) ); // Hello Ada
Console.WriteLine( attempts );                                       // 3
```

For delays, circuit breakers, and the limits of this approach, see [Resilience](middleware/resilience.html).

## Fall Back to Another Source

A wrap can also replace a result that did not arrive:

```csharp
public static class FallbackExtensions
{
    public static IPipelineBuilder<TStart, TOutput> OrElseAsync<TStart, TOutput>(
        this IPipelineBuilder<TStart, TOutput> builder, FunctionAsync<TStart, TOutput> fallback )
    {
        return builder.WrapAsync( async ( context, argument, next ) =>
        {
            try
            {
                return await next( context, argument );
            }
            catch ( Exception exception ) when ( exception is not OperationCanceledException )
            {
                context.Logger?.LogWarning( exception, "Using the fallback" );
                return await fallback( context, argument );
            }
        } );
    }
}
```

```csharp
var getPrice = PipelineFactory
    .Start<string>()
    .Pipe<string, string, decimal>( ( ctx, sku ) => throw new TimeoutException() )
    .OrElseAsync( ( ctx, sku ) => Task.FromResult( 9m ) )
    .Build();

Console.WriteLine( await getPrice( new PipelineContext(), "A1" ) ); // 9
```

The wrap covers steps that throw. A composed command records its exception instead, and the context keeps it, so put the fallback inside the
command that can fail.

## Undo Completed Work

Some work cannot share a [transaction](middleware/transactions.html), such as calls to other services. Let each step that changes
something register how to undo it. When the pipeline fails, a wrap undoes the changes in reverse order:

```csharp
public static class CompensationExtensions
{
    private const string Key = "Compensations";

    public static void OnFailure( this IPipelineContext context, Func<Task> undo )
    {
        if ( context.Items.TryGetValue<Stack<Func<Task>>>( Key, out var stack ) )
            stack.Push( undo );
    }

    public static IPipelineBuilder<TStart, TOutput> WithCompensation<TStart, TOutput>(
        this IPipelineBuilder<TStart, TOutput> builder )
    {
        return builder.WrapAsync( async ( context, argument, next ) =>
        {
            var stack = new Stack<Func<Task>>();
            context.Items.SetValue( Key, stack );

            try
            {
                var result = await next( context, argument );

                if ( !context.Success )
                    await UndoAsync( stack );

                return result;
            }
            catch
            {
                await UndoAsync( stack );
                throw;
            }
        } );
    }

    private static async Task UndoAsync( Stack<Func<Task>> stack )
    {
        while ( stack.TryPop( out var undo ) )
            await undo();
    }
}
```

```csharp
var book = PipelineFactory
    .Start<string>()
    .Call( ( ctx, trip ) =>
    {
        Console.WriteLine( "Book flight" );
        ctx.OnFailure( async () => Console.WriteLine( "Cancel flight" ) );
    } )
    .Call( ( ctx, trip ) =>
    {
        Console.WriteLine( "Book hotel" );
        ctx.OnFailure( async () => Console.WriteLine( "Cancel hotel" ) );
    } )
    .Call( ( ctx, trip ) => throw new InvalidOperationException( "Card declined" ) )
    .WithCompensation()
    .Build();

await book( new PipelineContext(), "Oslo" );
```

```text title="Output"
Book flight
Book hotel
Cancel hotel
Cancel flight
```

:::caution
The undo steps are lost if the process stops halfway. When that must not happen, store the state of the process in a database, or use a
workflow engine.
:::

## Process Elements in Parallel

[`ForEach`](syntax/collections.html) handles one element at a time, and [`WaitAll`](syntax/parallel.html) runs a fixed set of branches. To
handle many elements at once, with a limit, use `Parallel.ForEachAsync` in a step:

```csharp
public static class ParallelExtensions
{
    public static IPipelineBuilder<TStart, IReadOnlyList<TElement>> ForEachParallelAsync<TStart, TElement>(
        this IPipelineBuilder<TStart, IReadOnlyList<TElement>> builder,
        int maxParallelism,
        ProcedureAsync<TElement> body )
    {
        return builder.CallAsync( async ( context, elements ) =>
        {
            var options = new ParallelOptions
            {
                MaxDegreeOfParallelism = maxParallelism,
                CancellationToken = context.CancellationToken
            };

            await Parallel.ForEachAsync( elements, options, async ( element, _ ) =>
            {
                var child = context.Clone( throws: true );
                await body( child, element );
            } );
        }, nameof( ForEachParallelAsync ) );
    }
}
```

```csharp
var total = 0;

var countWords = PipelineFactory
    .Start<string>()
    .Pipe( ( ctx, text ) => text.Split( ' ' ).Length )
    .Call( ( ctx, count ) => Interlocked.Add( ref total, count ) )
    .BuildAsProcedure();

var pipeline = PipelineFactory
    .Start<IReadOnlyList<string>>()
    .ForEachParallelAsync( maxParallelism: 4, countWords )
    .Build();

await pipeline( new PipelineContext(), ["one two", "three", "four five six"] );

Console.WriteLine( total ); // 6
```

Each element gets its own copy of the context. `throws: true` makes a built pipeline throw its exception, so that the first failure stops
the loop and reaches the outer pipeline. The copies share `Items`, so do not write to them from the body.

## Build a Pipeline at Run Time

A builder is a value. Add steps to it in a loop, for example from configuration or from the services in the container:

```csharp
public interface IPriceRule
{
    decimal Apply( IPipelineContext context, decimal price );
}

public class MemberDiscount : IPriceRule
{
    public decimal Apply( IPipelineContext context, decimal price ) => price * 0.9m;
}

public class ShippingFee : IPriceRule
{
    public decimal Apply( IPipelineContext context, decimal price ) => price + 5;
}

public static class PricePipeline
{
    public static FunctionAsync<decimal, decimal> Create( IEnumerable<IPriceRule> rules )
    {
        IPipelineBuilder<decimal, decimal> builder = PipelineFactory.Start<decimal>();

        foreach ( var rule in rules )
            builder = builder.Pipe( rule.Apply, rule.GetType().Name );

        return builder.Build();
    }
}
```

```csharp
var price = PricePipeline.Create( [new MemberDiscount(), new ShippingFee()] );

Console.WriteLine( await price( new PipelineContext(), 100m ) == 95m ); // True
```

Every method returns a new builder and leaves the old one as it was, so remember to assign the result. Build once, and reuse the function.

## Combine Them

Extensions chain like built-in methods. Order the wraps from the inside out:

```csharp
var pipeline = PipelineFactory
    .Start<string>()
    .Pipe<string, string, string>( ( ctx, id ) => throw new HttpRequestException() )
    .WithRetry( maxAttempts: 2 )                                  // first try again
    .OrElseAsync( ( ctx, id ) => Task.FromResult( "cached" ) )    // then give up and fall back
    .Build();

Console.WriteLine( await pipeline( new PipelineContext(), "x" ) ); // cached
```

See [Middleware Order](middleware/ordering.html) for the rules.
