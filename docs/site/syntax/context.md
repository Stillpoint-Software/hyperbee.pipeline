---
title: The Context
description: "Use IPipelineContext to share data between steps, resolve services, log, and read the outcome of a run."
parent: Building Pipelines
nav_order: 8
---

# The Context

Every step and every piece of middleware receives an `IPipelineContext`. It belongs to one run of one pipeline, including the
child pipelines and commands inside it.

## Create a Context

| You have | Create it with |
| -------- | -------------- |
| A command | `ExecuteAsync` creates it for you |
| Dependency injection | `IPipelineContextFactory.Create( logger, cancellationToken )` |
| Neither | `new PipelineContext()` or `new PipelineContext( cancellationToken )` |

```csharp
public class ReportJob( IPipelineContextFactory contextFactory, ILogger<ReportJob> logger )
{
    private static readonly FunctionAsync<DateOnly, string> Report = PipelineFactory
        .Start<DateOnly>()
        .Pipe( ( ctx, day ) => $"Report for {day:O}" )
        .Build();

    public async Task<string> RunAsync( DateOnly day, CancellationToken cancellation )
    {
        var context = contextFactory.Create( logger, cancellation );
        var report = await Report( context, day );

        context.ThrowIfError();

        return report;
    }
}
```

A context made with `new` has no service provider and no logger, unless you set them. Code that may run with either should use
`context.Logger?.`.

Use a new context for each run. An error or a cancellation stays on the context, and the next pipeline to use it would stop at
once.

## Share Data Between Steps

Pass data through the pipeline's value when you can. When a later step or some middleware needs something that is not part of the
value, put it in `Items`:

```csharp
var pipeline = PipelineFactory
    .Start<string>()
    .Call( ( ctx, arg ) => ctx.Items.SetValue( "received", arg.Length ) )
    .Pipe( ( ctx, arg ) => arg.Trim() )
    .Pipe( ( ctx, arg ) => ctx.Items.TryGetValue<int>( "received", out var length )
        ? $"{arg} ({length})"
        : arg
    )
    .Build();

Console.WriteLine( await pipeline( new PipelineContext(), " hi " ) ); // hi (4)
```

Keys ignore case. `TryGetValue` returns `false` when the key is missing, but throws an `InvalidCastException` when the stored value
has another type. Wrapping each key in a pair of extension methods keeps the key and the type together:

```csharp
public static class TenantContextExtensions
{
    private const string TenantKey = "tenant";

    public static void SetTenant( this IPipelineContext context, string tenant )
    {
        context.Items.SetValue( TenantKey, tenant );
    }

    public static string GetTenant( this IPipelineContext context )
    {
        return context.Items.TryGetValue<string>( TenantKey, out var tenant ) ? tenant : null;
    }
}
```

## Resolve Services

`context.ServiceProvider` gives middleware access to services:

```csharp
public static class ClockMiddleware
{
    public static IPipelineBuilder<TStart, TOutput> WithStartTime<TStart, TOutput>(
        this IPipelineBuilder<TStart, TOutput> builder )
    {
        return builder.WrapAsync( async ( context, argument, next ) =>
        {
            var clock = context.ServiceProvider.GetRequiredService<TimeProvider>();
            context.Items.SetValue( "started", clock.GetUtcNow() );

            return await next( context, argument );
        } );
    }
}
```

What it can resolve depends on how you registered pipelines. In a command or a profile, prefer constructor injection. See
[Dependency Injection](../dependency-injection.html).

## Read the Outcome

| Member | Meaning |
| ------ | ------- |
| `Success` | There was no error, and nothing canceled the pipeline |
| `IsError`, `Exception` | A step threw, and this is the exception |
| `IsCanceled` | The pipeline stopped early, or the caller canceled it |
| `CancellationValue` | The value that the pipeline was canceled with |
| `ThrowIfError()` | Rethrows the exception, if there is one |

See [Cancellation](cancellation.html#tell-the-outcomes-apart) for how these combine.

## Identify the Current Step

`Name` is the name of the current step or wrap, and `Id` is a number that is unique within the run. Both are only useful inside
middleware, and in the steps themselves. See [Name a step](statements.html#name-a-step).
