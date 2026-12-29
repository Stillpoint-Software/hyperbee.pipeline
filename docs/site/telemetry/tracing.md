---
title: Tracing
description: "Create a span for each pipeline run and each step with ActivitySource, and record errors and outcomes on them."
parent: Telemetry
nav_order: 2
---

# Tracing

A trace shows one request as a tree of spans. A wrap creates the span for a run, and a hook creates one for each step.

## Trace Runs and Steps

```csharp
using System.Diagnostics;

public static class TracingMiddleware
{
    public const string SourceName = "MyCompany.Orders";

    private static readonly ActivitySource Source = new( SourceName );

    public static IPipelineBuilder<TStart, TOutput> WithTracing<TStart, TOutput>(
        this IPipelineBuilder<TStart, TOutput> builder )
    {
        var operation = typeof( TStart ).Name;

        return builder.WrapAsync( ( context, argument, next ) =>
            TraceAsync( operation, context, () => next( context, argument ) ) );
    }

    public static IPipelineStartBuilder<TStart, TOutput> WithStepTracing<TStart, TOutput>(
        this IPipelineStartBuilder<TStart, TOutput> builder )
    {
        return builder.HookAsync( ( context, argument, next ) =>
            TraceAsync( context.Name ?? "branch", context, () => next( context, argument ) ) );
    }

    private static async Task<T> TraceAsync<T>( string name, IPipelineContext context, Func<Task<T>> next )
    {
        using var activity = Source.StartActivity( name );

        try
        {
            var result = await next();

            // An error in a composed command does not throw. It is on the context.
            if ( context.IsError )
                activity?.SetStatus( ActivityStatusCode.Error, context.Exception.Message );
            else if ( context.IsCanceled )
                activity?.SetTag( "pipeline.canceled", true );

            return result;
        }
        catch ( Exception exception )
        {
            activity?.SetStatus( ActivityStatusCode.Error, exception.Message );
            activity?.AddException( exception );
            throw;
        }
    }
}
```

`StartActivity` returns `null` when nobody listens, so the middleware costs little when tracing is off. `AddException` needs .NET 9 or
later.

The name of a branch in [`WaitAll`](../syntax/parallel.html) is `null`, which is why the hook has a fallback.

## See the Tree

This listener prints the spans in place of an exporter:

```csharp
using System.Diagnostics;

using var listener = new ActivityListener
{
    ShouldListenTo = source => source.Name == TracingMiddleware.SourceName,
    Sample = ( ref ActivityCreationOptions<ActivityContext> _ ) => ActivitySamplingResult.AllData,
    ActivityStopped = activity => Console.WriteLine( $"{activity.Parent?.OperationName ?? "(root)"} > {activity.OperationName} {activity.Status}" )
};

ActivitySource.AddActivityListener( listener );

var placeOrder = PipelineFactory
    .Start<PlaceOrder>()
    .WithStepTracing()
    .Pipe( ( ctx, request ) => new Order( Guid.NewGuid(), request.CustomerId, 10 ), "price" )
    .Call( ( ctx, order ) => throw new InvalidOperationException( "Out of stock" ), "reserve" )
    .WithTracing()
    .Build();

await placeOrder( new PipelineContext(), new PlaceOrder( "c-1", [] ) );
```

```text title="Output"
PlaceOrder > price Unset
PlaceOrder > reserve Error
(root) > PlaceOrder Error
```

A child span ends before its parent, so the root comes last.

## Choose Good Names

The examples name a run after its input type. That works well when each command has a request type of its own, such as `PlaceOrder`, and
badly for a `Guid`. When your inputs are not that specific, pass the name:

```csharp
using System.Diagnostics;

public static class NamedTracing
{
    private static readonly ActivitySource Source = new( "MyCompany.Orders" );

    public static IPipelineBuilder<TStart, TOutput> WithTracing<TStart, TOutput>(
        this IPipelineBuilder<TStart, TOutput> builder, string operation )
    {
        return builder.WrapAsync( async ( context, argument, next ) =>
        {
            using var activity = Source.StartActivity( operation );
            return await next( context, argument );
        } );
    }
}
```

Keep names constant. Put ids and other values that vary in tags.

## Decide What to Trace

- **Runs** are a good default. Composed commands become child spans on their own.
- **Steps** help you find a slow one, but a loop over a thousand elements creates a thousand spans. Add step tracing to the profiles that
  need it.
- **Outgoing calls** have their own instrumentation, for `HttpClient` and for most database clients. Their spans appear under the step that
  made the call.

## Add Tags from a Step

A step can add to the current span:

```csharp
using System.Diagnostics;

public static class OrderSteps
{
    public static Order TagOrder( IPipelineContext context, Order order )
    {
        Activity.Current?.SetTag( "order.id", order.Id );
        return order;
    }
}
```
