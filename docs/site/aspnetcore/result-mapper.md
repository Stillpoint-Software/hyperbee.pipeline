---
title: Result Mapper
description: "Map exceptions, failures, and cancellations to your own HTTP responses with ResultMapper, per endpoint or for all."
parent: ASP.NET Core
nav_order: 2
---

# Result Mapper

`ToResult` uses a `ResultMapper` to turn outcomes into responses. Replace it to change them.

## For All Endpoints

Extend `ResultMapper` and override what you want to change:

```csharp
using Hyperbee.Pipeline.AspNetCore;

public class ConcurrencyException : Exception;

public class OrderResultMapper : ResultMapper
{
    public override IResult MapException( Exception exception ) => exception switch
    {
        ConcurrencyException => Results.Problem( "The order was changed. Reload it and try again.", statusCode: 409 ),
        TimeoutException => Results.Problem( "A service did not answer in time.", statusCode: 504 ),
        _ => base.MapException( exception )
    };
}
```

Register it, inject it, and pass it to `ToResult`:

```csharp
using Hyperbee.Pipeline.AspNetCore;

builder.Services.AddSingleton<ResultMapper, OrderResultMapper>();
```

```csharp
using Hyperbee.Pipeline.AspNetCore;
using Hyperbee.Pipeline.AspNetCore.Extensions;

app.MapPost( "/orders", async (
    PlaceOrder request,
    ICommandFunction<PlaceOrder, Order> placeOrder,
    ResultMapper mapper,
    CancellationToken cancellation ) =>
{
    var result = await placeOrder.ExecuteAsync( request, cancellation );
    return result.ToResult( mapper );
} );
```

Registration alone is not enough. `ToResult()` without a mapper always uses the default one.

## What You Can Override

`ToResult` looks at the outcome in this order, and stops at the first that applies:

| Order | Outcome | Method | Default |
| ----- | ------- | ------ | ------- |
| 1 | Validation failures | `GetStatusCode`, `GetPriorityStatusCode`, `MapValidationFailures` | Problem details with the status of the failure type |
| 2 | Canceled | `MapCancellation` | The cancellation value, if it is an `IResult`. Otherwise continue |
| 3 | Exception | `MapException` | A generic 500 |
| 4 | Success | `MapSuccess` | `200`, or `404` for `null` |

- `MapException` can return `null`. `ToResult` then throws a `CommandException` that contains the original, for your exception handling
  middleware to deal with.
- `MapCancellation` can return `null` to continue with the next step.
- A `PipelineValidationException` is treated as validation failures, and does not reach `MapException`.

### Add a Failure Type

```csharp
using Hyperbee.Pipeline.AspNetCore;
using Hyperbee.Pipeline.Validation;

public class ConflictFailure( string propertyName, string errorMessage )
    : ApplicationValidationFailure( propertyName, errorMessage );

public class ConflictResultMapper : ResultMapper
{
    public override int GetStatusCode( IValidationFailure failure )
    {
        return failure is ConflictFailure ? StatusCodes.Status409Conflict : base.GetStatusCode( failure );
    }
}
```

### Handle a Client That Went Away

When a client disconnects, a step that observes the token throws an `OperationCanceledException`. By default this becomes a 500 that
nobody receives, but that shows up in your metrics. Status 499 keeps it apart from real errors:

```csharp
using Hyperbee.Pipeline.AspNetCore;

public class DisconnectResultMapper : ResultMapper
{
    public override IResult MapException( Exception exception )
    {
        return exception is OperationCanceledException
            ? Results.StatusCode( StatusCodes.Status499ClientClosedRequest )
            : base.MapException( exception );
    }
}
```

## For One Endpoint

`ResultMapper.Create` makes a mapper from functions. Those that you leave out keep their default:

```csharp
using Hyperbee.Pipeline.AspNetCore;

var mapper = ResultMapper.Create(
    mapException: exception => exception is TimeoutException
        ? Results.Problem( "Try again later.", statusCode: 504 )
        : ResultMapper.Default.MapException( exception )
);
```

A function that returns `null` for an exception makes `ToResult` throw, so end with the default as shown.

To look at the whole result first, pass a function that receives it. Return `null` to continue as usual:

```csharp
using Hyperbee.Pipeline.AspNetCore.Extensions;

app.MapGet( "/stock/{sku}", async ( string sku, ICommandFunction<string, int> getStock ) =>
{
    var result = await getStock.ExecuteAsync( sku );

    return result.ToResult( ( CommandResult<int> commandResult ) =>
        commandResult.Context.Success && commandResult.Result == 0
            ? Results.Text( "Sold out" )
            : null
    );
} );
```
