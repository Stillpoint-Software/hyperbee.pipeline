---
title: Designing Steps
description: "Decide where one pipeline step ends and the next begins, what belongs in middleware, and when a single step is enough."
parent: Building Pipelines
nav_order: 9
---

# Designing Steps

A pipeline can hold a whole operation in one step. It runs, but you lose most of what a pipeline gives you: hooks see one step, an error
names one step, and no part can be reused or retried alone. This page shows how to divide an operation.

## List the Steps First

Write the operation in plain words before you write code. To refund an order:

1. Load the order.
2. If the request is late, deduct a fee.
3. Send the payment, and try again if the network fails.
4. Save the refund.
5. Create the receipt.

Each line becomes a step, and its words become the name of the method.

## Where to Split

| Start a new step when | Use |
| --------------------- | --- |
| You load something, or call another service | `PipeAsync` |
| You save or send something | `CallAsync` |
| A part runs only sometimes | `PipeIf` or `CallIf` |
| You build the response from the data | `Pipe` |
| A part needs its own retry or transaction | A child pipeline with a wrap |
| The name of the method needs an "and" | Two steps |

## Before and After

This command does everything in one step:

```csharp
public class RefundOrderCommand(
    IOrderStore store,
    IPaymentGateway payments,
    IPipelineContextFactory pipelineContextFactory,
    ILogger<RefundOrderCommand> logger
) : CommandFunction<RefundOrder, Receipt>( pipelineContextFactory, logger )
{
    protected override FunctionAsync<RefundOrder, Receipt> CreatePipeline()
    {
        return PipelineFactory
            .Start<RefundOrder>()
            .PipeAsync( RefundAsync )
            .Build();
    }

    private async Task<Receipt> RefundAsync( IPipelineContext context, RefundOrder request )
    {
        var order = await store.FindAsync( request.OrderId, context.CancellationToken );

        if ( order is null )
            throw new InvalidOperationException( "The order was not found." );

        var amount = order.Total;

        if ( request.RequestedOn > order.PlacedOn.AddDays( 30 ) )
            amount *= 0.9m;

        for ( var attempt = 1; ; attempt++ )
        {
            try
            {
                await payments.RefundAsync( order.Id, amount, context.CancellationToken );
                break;
            }
            catch ( HttpRequestException ) when ( attempt < 3 )
            {
                context.Logger?.LogWarning( "Refund attempt {Attempt} failed", attempt );
            }
        }

        await store.SaveRefundAsync( order.Id, amount, context.CancellationToken );

        return new Receipt( order.Id, amount );
    }
}
```

Divided into steps, `CreatePipeline` reads like the list:

```csharp
using Hyperbee.Pipeline.Validation;

public class RefundOrderCommand(
    IOrderStore store,
    IPaymentGateway payments,
    IPipelineContextFactory pipelineContextFactory,
    ILogger<RefundOrderCommand> logger
) : CommandFunction<RefundOrder, Receipt>( pipelineContextFactory, logger )
{
    private record Refund( RefundOrder Request, Order Order, decimal Amount );

    protected override FunctionAsync<RefundOrder, Receipt> CreatePipeline()
    {
        return PipelineFactory
            .Start<RefundOrder>()
            .PipeAsync( LoadOrderAsync )
            .PipeIf( IsLate, late => late
                .Pipe( DeductLateFee )
            )
            .Call( payment => payment
                .CallAsync( SendPaymentAsync )
                .WithRetry( maxAttempts: 3 )
            )
            .CallAsync( SaveRefundAsync )
            .Pipe( CreateReceipt )
            .Build();
    }

    private async Task<Refund> LoadOrderAsync( IPipelineContext context, RefundOrder request )
    {
        var order = await store.FindAsync( request.OrderId, context.CancellationToken );

        if ( order is null )
        {
            context.FailAfter( "The order was not found.", nameof( request.OrderId ) );
            return null;
        }

        return new Refund( request, order, order.Total );
    }

    private static bool IsLate( IPipelineContext context, Refund refund )
    {
        return refund.Request.RequestedOn > refund.Order.PlacedOn.AddDays( 30 );
    }

    private static Refund DeductLateFee( IPipelineContext context, Refund refund )
    {
        return refund with { Amount = refund.Amount * 0.9m };
    }

    private async Task SendPaymentAsync( IPipelineContext context, Refund refund )
    {
        await payments.RefundAsync( refund.Order.Id, refund.Amount, context.CancellationToken );
    }

    private async Task SaveRefundAsync( IPipelineContext context, Refund refund )
    {
        await store.SaveRefundAsync( refund.Order.Id, refund.Amount, context.CancellationToken );
    }

    private static Receipt CreateReceipt( IPipelineContext context, Refund refund )
    {
        return new Receipt( refund.Order.Id, refund.Amount );
    }
}
```

`WithRetry` is the extension method from [Advanced Patterns](../advanced-patterns.html#custom-retry-wrap). Any pipeline can use it. Here it
surrounds only the payment, so a retry does not load the order again.

When the payment fails, `context.FailedStep` shows the difference:

| Version | `FailedStep` |
| ------- | ------------ |
| One step | `RefundAsync` |
| Divided | `WithRetry > SendPaymentAsync` |

## Carry Data Between Steps

When later steps need more than the last result, pass a small private record, such as `Refund` above. Change it with `with`, so that each step
returns what it did.

Do not keep the data of a run in fields of the command. Runs can share the instance. See
[The Pipeline Is Built Once](../command-pattern.html#the-pipeline-is-built-once).

## Move Repeated Code to Middleware

Code that surrounds the work of a step usually belongs in middleware:

| In the body of a step | Use |
| --------------------- | --- |
| A stopwatch, or log entries for begin and end | A [hook](../middleware/hooks.html) for each step, or a [wrap](../middleware/wraps.html) for the whole run |
| `try` and `catch` that turn an exception into a failure | [`WithExceptionHandling`](../middleware/exception-handling.html) |
| A retry loop or a timeout | A [wrap](../middleware/resilience.html) |
| Begin and commit of a transaction | A [wrap](../middleware/transactions.html) |
| A permission check | [`RequireAuth`](../security/claims-checks.html) |
| Checks of the input | [`ValidateAsync`](../validation.html) |

Write the middleware as an extension method, so that other pipelines can use it. See
[Write Reusable Middleware](../middleware.html#write-reusable-middleware). When several pipelines share a step, make that an
[extension method](../extending.html) too.

## Share Middleware Between Commands

An extension method saves you from writing middleware twice, but every command must still remember to call it. How many pipelines need the
behavior decides where it goes:

| Needed by | Use |
| --------- | --- |
| Some steps of one pipeline | A child pipeline with a wrap, as in the example above |
| A few pipelines | An extension method |
| Every pipeline | A [middleware provider](../middleware/providers.html), or a default profile |
| Every command of one kind, such as HTTP or database | A [profile](../pipeline-profiles.html), used through a pipeline factory |

These lines, repeated in every command that calls another service, are a sign that you need a profile:

```csharp
return PipelineFactory
    .Start<string>()
    .WithStepLogging()
    .PipeAsync( GetRateAsync )
    .WithRetry( 3 )
    .WithTiming()
    .Build();
```

With a factory for that kind of command, only the step is left:

```csharp
return pipelines.Create<string, Rate>( builder =>
    builder
        .PipeAsync( GetRateAsync )
);
```

[Pipeline Profiles](../pipeline-profiles.html) shows how to define the profiles and the factory, here an `IHttpPipelineFactory` that the command
injects.

- Do not write a profile for one command. Wait until about three repeat the same middleware.
- Do not add middleware to a command when its profiles already apply it. Two retries of 3 make up to 9 attempts.
- Put a retry in the command that makes the request. A command that only combines others never sees their exceptions, so a retry there does
  not run.

## When One Step Is Enough

More steps are not always better. Keep one step when:

- The operation is one call, such as reading a record. The pipeline still adds validation, logging, and claims checks.
- The lines make sense only together, such as a calculation or the body of a loop.
- A split would only pass the same values along, with nothing to name.

## Check the Result

`Describe` lists the steps of a built pipeline. If the list does not tell you what the operation does, divide or rename the steps. See
[Debugging](../troubleshooting/debugging.html).
