---
name: hyperbee-pipeline
description: Design and write pipelines, commands, and middleware with the Hyperbee.Pipeline .NET library. Use when adding or changing code that uses PipelineFactory, CommandFunction, CommandProcedure, Pipe, Call, HookAsync, or WrapAsync, and when reviewing such code or splitting a large step.
---

# Hyperbee.Pipeline

A pipeline should read as a list of what the operation does. The usual mistake is one `PipeAsync( DoEverythingAsync )`: hooks see one step,
errors name one step, and nothing can be reused or retried alone.

## Design before you write

1. **List the steps in plain words.** Do this before any code. Each line becomes a step, and its words become the method name.
2. **Split** where the operation loads something, calls a service, saves or sends something, makes a decision, or builds the response. If a
   name needs "and", split it.
3. **Look for what exists.** Search the repository for extension methods on `IPipelineBuilder` and `IPipelineStartBuilder`, and for
   `PipelineProfile` and `IPipelineMiddlewareProvider`. Use them before you write your own.
4. **Move what surrounds the work into middleware.** Logging, timing, retries, transactions, and exception mapping do not belong in a step.
5. **Stop there.** An operation that is one call can be one step. Do not split lines that make sense only together.

## Choose the shape

| Need | Use |
| ---- | --- |
| Change the value | `Pipe`, `PipeAsync` |
| Side effect that keeps the value (save, send, log) | `Call`, `CallAsync` |
| Part that runs only sometimes | `PipeIf`, `CallIf`. The child of `PipeIf` must return the type that it received |
| Around **each** step | `HookAsync`, right after `Start` |
| Around **all** the steps before it | `WrapAsync`, after those steps. The last wrap is the outermost |
| Around **some** steps | A child pipeline with its own wrap: `.Call( b => b.CallAsync( SendAsync ).WithRetry() )` |
| Step or middleware used by several pipelines | An extension method |
| Operation with its own services | A command: `CommandFunction<TStart, TOutput>` or `CommandProcedure<TStart>` |

## Example

```csharp
public class RefundOrderCommand(
    IOrderStore store,
    IPaymentGateway payments,
    IPipelineContextFactory pipelineContextFactory,
    ILogger<RefundOrderCommand> logger
) : CommandFunction<RefundOrder, Receipt>( pipelineContextFactory, logger )
{
    // Carries data between steps. Change it with "with". Never keep the data of a run in fields.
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
                .WithRetry( maxAttempts: 3 )    // an extension method around WrapAsync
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

    private static Refund DeductLateFee( IPipelineContext context, Refund refund )
    {
        return refund with { Amount = refund.Amount * 0.9m };
    }

    // ... one short method for each of the other steps
}
```

## Reusable middleware

Extend `IPipelineStartBuilder` for a hook and `IPipelineBuilder` for a wrap, leave the type parameters open, and return the same type:

```csharp
public static class TimingMiddleware
{
    public static IPipelineBuilder<TStart, TOutput> WithTiming<TStart, TOutput>( this IPipelineBuilder<TStart, TOutput> builder )
    {
        return builder.WrapAsync( async ( context, argument, next ) =>
        {
            var started = Stopwatch.GetTimestamp();
            var result = await next( context, argument );

            context.Logger?.LogInformation( "Completed in {Elapsed}", Stopwatch.GetElapsedTime( started ) );
            return result;
        } );
    }
}
```

## Share middleware between commands

- **If the repository has pipeline factories** (interfaces that extend `IComposedPipelineFactory`), inject the one for this kind of command,
  and call `pipelines.Create<TStart, TOutput>( builder => builder... )` instead of `PipelineFactory.Start`. Read its profiles first. Do not add
  middleware that they already apply. Two retries of 3 make up to 9 attempts.
- **If about three commands repeat the same middleware**, suggest a `PipelineProfile` and a factory to the user. Do not create one for a
  single command.
- **Put a retry in the command that makes the request.** A command that only combines others never sees their exceptions, so a retry there
  does not run. Use the default factory for it, not one that opens a transaction.

## Get these right

- Start with `PipelineFactory.Start<T>()`. There is no `PipelineBuilder.Start`.
- Every step receives the context first: `( context, value )`.
- Never pass an `async` lambda to `Pipe` or `Call`. Use `PipeAsync` or `CallAsync`.
- A built pipeline and `ExecuteAsync` do not throw when a step fails. Check `context.Success`, or call `context.ThrowIfError()`.
- For an expected failure, such as a missing record, call `context.FailAfter( ... )` from `Hyperbee.Pipeline.Validation`. Do not throw.
- `CreatePipeline` runs once for each instance. Decisions that depend on the input belong in a step or a condition.
- Pass `context.CancellationToken` to async calls.
- `context.Logger` can be `null`.

## Check your work

- `CreatePipeline` alone tells a reader what the operation does.
- No step has its own stopwatch, retry loop, or transaction.
- No middleware is applied twice, by the command and by a profile.
- Each step is one job that you can name without "and".
- The code builds, and a test covers a failure as well as a success.

## Read more

Fetch these when you need them:

- Designing steps: https://stillpoint-software.github.io/hyperbee.pipeline/syntax/designing-steps.md
- Middleware: https://stillpoint-software.github.io/hyperbee.pipeline/middleware.md
- Profiles and factories: https://stillpoint-software.github.io/hyperbee.pipeline/pipeline-profiles.md
- Commands: https://stillpoint-software.github.io/hyperbee.pipeline/command-pattern.md
- Testing: https://stillpoint-software.github.io/hyperbee.pipeline/testing.md
- All pages: https://stillpoint-software.github.io/hyperbee.pipeline/llms.txt
