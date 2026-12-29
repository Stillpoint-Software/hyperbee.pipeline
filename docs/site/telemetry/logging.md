---
title: Logging
description: "Log pipeline steps and runs with ILogger, and connect the log entries of one run with a scope."
parent: Telemetry
nav_order: 1
---

# Logging

## The Logger of a Run

`context.Logger` is the logger of the current run. In a command it is the logger that you passed to the base class, so its category is the
command. Composed commands log with the logger of the outer one.

It is `null` when the context was created without a logger, so use `context.Logger?.` in middleware.

## Log Each Run

A wrap logs one entry for each run, with its outcome:

```csharp
using System.Diagnostics;
using Hyperbee.Pipeline.Validation;

public static partial class RunLogging
{
    public static IPipelineBuilder<TStart, TOutput> WithRunLogging<TStart, TOutput>(
        this IPipelineBuilder<TStart, TOutput> builder )
    {
        var operation = typeof( TStart ).Name;

        return builder.WrapAsync( async ( context, argument, next ) =>
        {
            var started = Stopwatch.GetTimestamp();

            try
            {
                var result = await next( context, argument );
                var elapsed = Stopwatch.GetElapsedTime( started ).TotalMilliseconds;

                if ( context.Logger is { } logger )
                {
                    if ( context.IsError )
                        LogFailed( logger, context.Exception, operation, elapsed );
                    else if ( !context.IsValid() )
                        LogInvalid( logger, operation, context.ValidationFailures().Count(), elapsed );
                    else
                        LogCompleted( logger, operation, elapsed );
                }

                return result;
            }
            catch ( Exception exception )
            {
                if ( context.Logger is { } logger )
                    LogFailed( logger, exception, operation, Stopwatch.GetElapsedTime( started ).TotalMilliseconds );

                throw;
            }
        } );
    }

    [LoggerMessage( LogLevel.Information, "{Operation} completed in {ElapsedMs} ms" )]
    private static partial void LogCompleted( ILogger logger, string operation, double elapsedMs );

    [LoggerMessage( LogLevel.Information, "{Operation} rejected with {FailureCount} failures in {ElapsedMs} ms" )]
    private static partial void LogInvalid( ILogger logger, string operation, int failureCount, double elapsedMs );

    [LoggerMessage( LogLevel.Error, "{Operation} failed after {ElapsedMs} ms" )]
    private static partial void LogFailed( ILogger logger, Exception exception, string operation, double elapsedMs );
}
```

`LoggerMessage` generates logging code that costs almost nothing when the level is turned off.

## Log Each Step

A hook logs every step. Use a lower level, because there are many:

```csharp
public static class StepLogging
{
    public static IPipelineStartBuilder<TStart, TOutput> WithStepLogging<TStart, TOutput>(
        this IPipelineStartBuilder<TStart, TOutput> builder )
    {
        return builder.HookAsync( async ( context, argument, next ) =>
        {
            context.Logger?.LogDebug( "Begin {Step} ({StepId})", context.Name, context.Id );
            var result = await next( context, argument );
            context.Logger?.LogDebug( "End {Step} ({StepId})", context.Name, context.Id );

            return result;
        } );
    }
}
```

`context.Name` is the name of the method or the command, the text of the lambda, or the name that you gave to the step. See [Name a step](../syntax/statements.html#name-a-step).
`context.Id` tells two runs of the same step apart, for example in a loop.

## Connect the Entries of One Run

A logging scope adds the same properties to everything that is logged inside it, by your middleware, your steps, and the libraries that
they call:

```csharp
public static class ScopeMiddleware
{
    public static IPipelineBuilder<TStart, TOutput> WithLoggingScope<TStart, TOutput>(
        this IPipelineBuilder<TStart, TOutput> builder )
    {
        return builder.WrapAsync( async ( context, argument, next ) =>
        {
            using var scope = context.Logger?.BeginScope( new Dictionary<string, object>
            {
                ["Operation"] = typeof( TStart ).Name,
                ["RunId"] = Guid.NewGuid()
            } );

            return await next( context, argument );
        } );
    }
}
```

Add it as the outermost wrap, after the one that logs the run. Turn on scopes in your logging provider to see them.

When you also collect traces, log entries carry the trace id already, and you may not need a run id of your own.
