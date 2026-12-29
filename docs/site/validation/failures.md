---
title: Failures
description: "Record typed validation failures from a step with FailAfter, inspect them, and surface them in HTTP or in-process code."
parent: Validation
nav_order: 3
---

# Failures

Not every rule fits in a validator. Whether a record exists, or whether a user owns it, is known only after a lookup. A step can
record such a failure itself, and callers handle it like any other validation failure.

## Record a Failure

`FailAfter` records a failure and cancels the pipeline after the current step:

```csharp
using Hyperbee.Pipeline.Validation;

var pipeline = PipelineFactory
    .Start<Guid>()
    .PipeAsync( async ( ctx, id ) =>
    {
        var order = await store.FindAsync( id, ctx.CancellationToken );

        if ( order is null )
            ctx.FailAfter( new NotFoundValidationFailure( "Id", $"Order {id} was not found." ) );

        return order;
    } )
    .Pipe( ( ctx, order ) => order.Total ) // runs only when the order exists
    .Build();

var context = new PipelineContext();
await pipeline( context, Guid.Empty );

Console.WriteLine( context.IsValid() );                               // False
Console.WriteLine( context.ValidationFailures().Single().ErrorCode ); // NotFound
```

`FailAfter` does not leave the step. Return right after it, or use `else`.

## Failure Types

The type of a failure says what went wrong. [`ToResult`](../aspnetcore/results.html) uses it to choose the HTTP status:

| Type | `ErrorCode` | HTTP status |
| ---- | ----------- | ----------- |
| `ValidationFailure` | None | 422 |
| `ApplicationValidationFailure` | None | 422 |
| `NotFoundValidationFailure` | `NotFound` | 404 |
| `UnauthorizedValidationFailure` | `Unauthorized` | 401 |
| `ForbiddenValidationFailure` | `Forbidden` | 403 |

Each one takes a property name and a message. `ErrorCode` and `AttemptedValue` can be set.

For a plain failure, pass only a message. The property name is then the name of the calling method, so give one yourself when
clients read it:

```csharp
using Hyperbee.Pipeline.Validation;

public static class CreditSteps
{
    public static Order CheckCredit( IPipelineContext context, Order order )
    {
        if ( order.Total > 10_000 )
            context.FailAfter( "The total is over the credit limit.", nameof( Order.Total ) );

        return order;
    }
}
```

Derive from `ApplicationValidationFailure` to add types of your own, and map them in a
[result mapper](../aspnetcore/result-mapper.html).

## Record Several Failures

`FailAfter` replaces the failures that were recorded before. To report several at once, pass a list:

```csharp
using Hyperbee.Pipeline.Validation;

var pipeline = PipelineFactory
    .Start<PlaceOrder>()
    .Call( ( ctx, request ) =>
    {
        var failures = request.Lines
            .Where( line => line.Quantity > 100 )
            .Select( line => new ValidationFailure( line.Sku, "At most 100 of each." ) )
            .ToList();

        if ( failures.Count > 0 )
            ctx.SetValidationResult( failures, ValidationAction.CancelAfter );
    } )
    .Build();

var context = new PipelineContext();
await pipeline( context, new PlaceOrder( "c-1", [new OrderLine( "A1", 500, 1 ), new OrderLine( "B2", 200, 1 )] ) );

Console.WriteLine( context.ValidationFailures().Count() ); // 2
```

## Record a Failure and Continue

`AddValidationResult` adds a failure without canceling, so that later steps can add theirs. Stop when you have them all:

```csharp
using Hyperbee.Pipeline.Validation;

var pipeline = PipelineFactory
    .Start<Order>()
    .Call( ( ctx, order ) =>
    {
        if ( order.Total <= 0 )
            ctx.AddValidationResult( new ValidationFailure( "Total", "Must be positive." ) );
    } )
    .Call( ( ctx, order ) =>
    {
        if ( order.CustomerId == "" )
            ctx.AddValidationResult( new ValidationFailure( "CustomerId", "Is required." ) );
    } )
    .CancelIf( ( ctx, order ) => !ctx.IsValid() )
    .Call( ( ctx, order ) => Console.WriteLine( "Never reached" ) )
    .Build();

var context = new PipelineContext();
await pipeline( context, new Order( Guid.Empty, "", 0 ) );

foreach ( var failure in context.ValidationFailures() )
    Console.WriteLine( $"{failure.PropertyName}: {failure.ErrorMessage}" );
```

```text title="Output"
Total: Must be positive.
CustomerId: Is required.
```

## Read the Failures

| Method | Returns |
| ------ | ------- |
| `context.IsValid()` | `false` when there are failures. `true` when nothing was validated |
| `context.ValidationFailures()` | The failures, or an empty sequence |
| `context.GetValidationResult()` | The whole result, or `null` |
| `context.ClearValidationResult()` | Nothing. Removes the result, but does not undo a cancellation |

`IsValid` says nothing about exceptions. A pipeline that failed before it validated anything is still "valid", so check `IsError` or
`Success` as well.

## Surface Failures Outside HTTP

Where there is no HTTP response, throw. `ThrowIfInvalid` throws a `PipelineValidationException` that carries the failures:

```csharp
using Hyperbee.Pipeline.Validation;

var context = new PipelineContext();
context.FailAfter( new NotFoundValidationFailure( "Id", "Order 7 was not found." ) );

try
{
    context.ThrowIfError();
    context.ThrowIfInvalid();
}
catch ( PipelineValidationException exception )
{
    Console.WriteLine( exception.Message );                                    // Validation failed: Order 7 was not found.
    Console.WriteLine( exception.ValidationResult.Errors.Single().ErrorCode ); // NotFound
}
```

- It covers only validation failures. Call `ThrowIfError` as well, for exceptions.
- It does not throw for a plain cancellation.
- If the exception reaches the boundary of another pipeline, `ToResult` recognizes it. The response is still a 404, not a 500.
