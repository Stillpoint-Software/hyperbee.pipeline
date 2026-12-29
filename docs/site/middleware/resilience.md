---
title: Retries and Timeouts
description: "Retry or time out a group of steps with a wrap, use a Polly resilience pipeline, and avoid retrying what is not safe."
parent: Middleware
nav_order: 7
---

# Retries and Timeouts

A wrap decides when and how often its steps run, which makes it the place for retries and timeouts. The library does not include
these. The examples on this page are yours to copy and change.

## Retry

Call `next` again when it throws:

```csharp
public static class RetryMiddleware
{
    public static IPipelineBuilder<TStart, TOutput> WithRetry<TStart, TOutput>(
        this IPipelineBuilder<TStart, TOutput> builder, int maxAttempts )
    {
        return builder.WrapAsync( async ( context, argument, next ) =>
        {
            for ( var attempt = 1; ; attempt++ )
            {
                try
                {
                    return await next( context, argument );
                }
                catch ( HttpRequestException exception ) when ( attempt < maxAttempts )
                {
                    context.Logger?.LogWarning( exception, "Attempt {Attempt} failed", attempt );

                    var delay = TimeSpan.FromMilliseconds( 100 * Math.Pow( 2, attempt - 1 ) );
                    await Task.Delay( delay, context.CancellationToken );
                }
            }
        } );
    }
}
```

```csharp
var calls = 0;

var pipeline = PipelineFactory
    .Start<string>()
    .Pipe( ( ctx, arg ) => ++calls < 3 ? throw new HttpRequestException( "Unavailable" ) : $"{arg} after {calls} calls" )
    .WithRetry( maxAttempts: 3 )
    .Build();

Console.WriteLine( await pipeline( new PipelineContext(), "ok" ) ); // ok after 3 calls
```

Every step before the wrap runs again. Catch only the exceptions that are worth another try, and pass the cancellation token to the
delay so that a caller can give up.

### Put the Retry in the Command That Fails

A composed command records its exception on the context and does not throw it. A retry around the outer pipeline therefore never
sees it, and the context would already be canceled. Add the retry inside the command that makes the call:

```text
wrong:   Start ─ PipeAsync( fetchRate ) ─ WithRetry ─ Build        never retries
right:   Start ─ PipeAsync( GetRateAsync ) ─ WithRetry ─ Build     inside FetchRateCommand
```

### Retry Only What Is Safe to Repeat

The steps may have finished part of their work before they failed. Retry steps that only read, or that can run twice without harm, for
example because they send an idempotency key. Put a [transaction](transactions.html) inside the retry so that each attempt starts
clean.

## Time Out

Race the steps against a delay. The context has only one token, and canceling it would mark the run as canceled, so this wrap throws
a `TimeoutException` instead:

```csharp
public static class TimeoutMiddleware
{
    public static IPipelineBuilder<TStart, TOutput> WithTimeout<TStart, TOutput>(
        this IPipelineBuilder<TStart, TOutput> builder, TimeSpan timeout )
    {
        return builder.WrapAsync( async ( context, argument, next ) =>
            await next( context, argument ).WaitAsync( timeout, context.CancellationToken )
        );
    }
}
```

```csharp
var pipeline = PipelineFactory
    .Start<string>()
    .PipeAsync( async ( ctx, arg ) =>
    {
        await Task.Delay( 2000, ctx.CancellationToken );
        return arg;
    } )
    .WithTimeout( TimeSpan.FromMilliseconds( 50 ) )
    .Build();

var context = new PipelineContext();
await pipeline( context, "slow" );

Console.WriteLine( context.Exception.GetType().Name ); // TimeoutException
```

`WaitAsync` stops waiting, but it does not stop the step. The abandoned step keeps running until it ends or observes the context's
token, which is canceled when the error reaches the boundary. To limit an entire run, pass a token with a deadline to
`ExecuteAsync` instead. See [Cancel from outside](../syntax/cancellation.html#cancel-from-outside).

## Use Polly

[Polly](https://www.pollydocs.org/) adds backoff with jitter, circuit breakers, and rate limits. Its `ResiliencePipeline` fits
into a wrap:

```bash
dotnet add package Polly.Core
```

```csharp
using Polly;

public static class PollyMiddleware
{
    public static IPipelineBuilder<TStart, TOutput> WithResilience<TStart, TOutput>(
        this IPipelineBuilder<TStart, TOutput> builder, ResiliencePipeline resilience )
    {
        return builder.WrapAsync( async ( context, argument, next ) =>
            await resilience.ExecuteAsync(
                async _ => await next( context, argument ),
                context.CancellationToken
            )
        );
    }
}
```

```csharp
using Polly;
using Polly.Retry;

var resilience = new ResiliencePipelineBuilder()
    .AddRetry( new RetryStrategyOptions
    {
        ShouldHandle = new PredicateBuilder().Handle<HttpRequestException>(),
        MaxRetryAttempts = 3,
        Delay = TimeSpan.FromMilliseconds( 1 ),
        BackoffType = DelayBackoffType.Exponential,
        UseJitter = true
    } )
    .Build();

var calls = 0;

var pipeline = PipelineFactory
    .Start<string>()
    .Pipe( ( ctx, arg ) => ++calls < 3 ? throw new HttpRequestException( "Unavailable" ) : $"{arg} after {calls} calls" )
    .WithResilience( resilience )
    .Build();

Console.WriteLine( await pipeline( new PipelineContext(), "ok" ) ); // ok after 3 calls
```

Create the `ResiliencePipeline` once and share it. A circuit breaker keeps its state there.

Polly's timeout strategy cancels the token that it passes to the callback. The steps use the context's token and do not see that
one, so prefer the timeout above.

For calls made with `HttpClient`, consider
[Microsoft.Extensions.Http.Resilience](https://learn.microsoft.com/dotnet/core/resilience/http-resilience), which retries
the request and not the steps around it.
