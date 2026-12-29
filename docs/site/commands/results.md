---
title: Results and Errors
description: "Read the outcome of a command from CommandResult, in HTTP endpoints, background jobs, and other services."
parent: Commands
nav_order: 2
---

# Results and Errors

`ExecuteAsync` returns a `CommandResult<TOutput>`, or a `CommandResult` for a procedure.

| Member | Description |
| ------ | ----------- |
| `Result` | The output of the pipeline. The default value when it did not finish |
| `Context` | The context of the run, with the outcome |
| `CommandType` | The type of the command, for logging |

A result deconstructs into its parts:

```csharp
public class Reader( ICommandFunction<Guid, Order> getOrder )
{
    public async Task ReadAsync( Guid id )
    {
        var (context, order) = await getOrder.ExecuteAsync( id );

        if ( context.Success )
            Console.WriteLine( order.Total );
    }
}
```

:::caution
Look at the context before you use `Result`. After a failure, `Result` can be `null`, `0`, or the last value before the pipeline stopped.
:::

## In an HTTP Endpoint

`ToResult` from `Hyperbee.Pipeline.AspNetCore` maps every outcome to a response:

```csharp
using Hyperbee.Pipeline.AspNetCore.Extensions;

app.MapGet( "/orders/{id:guid}", async ( Guid id, ICommandFunction<Guid, Order> getOrder, CancellationToken cancellation ) =>
{
    var result = await getOrder.ExecuteAsync( id, cancellation );
    return result.ToResult();
} );
```

See [ASP.NET Core](../aspnetcore.html).

## In Other Code

In a background job or another service there is no response to map to. Turn failures back into exceptions:

```csharp
using Hyperbee.Pipeline.Validation;

public class NightlyJob( ICommandFunction<DateOnly, int> closeOrders, ILogger<NightlyJob> logger )
{
    public async Task RunAsync( DateOnly day, CancellationToken cancellation )
    {
        var (context, count) = await closeOrders.ExecuteAsync( day, cancellation );

        context.ThrowIfError();    // an exception from a step
        context.ThrowIfInvalid();  // a validation failure

        logger.LogInformation( "Closed {Count} orders", count );
    }
}
```

The two calls cover different things. An exception is not a validation failure, and a validation failure does not set
`context.Exception`.

Neither call reports a plain cancellation, such as a claims check that failed. If the command checks claims, look at `IsCanceled` too:

```csharp
public static class CommandResultExtensions
{
    public static TOutput GetValueOrThrow<TOutput>( this CommandResult<TOutput> result )
    {
        result.Context.ThrowIfError();

        if ( result.Context.IsCanceled )
            throw new OperationCanceledException( $"{result.CommandType?.Name} was canceled." );

        return result.Result;
    }
}
```

## Decide Case by Case

To handle some failures and pass on the rest, test for them in order:

```csharp
using Hyperbee.Pipeline.Validation;

public class Importer( ICommandFunction<string, Order> importOrder )
{
    public async Task<string> ImportAsync( string file )
    {
        var (context, order) = await importOrder.ExecuteAsync( file );

        if ( context.Exception is FileNotFoundException )
            return "The file is gone. Skipped.";

        context.ThrowIfError();

        if ( !context.IsValid() )
            return string.Join( " ", context.ValidationFailures().Select( failure => failure.ErrorMessage ) );

        return $"Imported {order.Id}";
    }
}
```
