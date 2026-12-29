---
title: Exception Mapping
description: "Turn expected exceptions into validation failures with WithExceptionHandling, and choose the HTTP status that they get."
parent: Middleware
nav_order: 6
---

# Exception Mapping

Some exceptions are expected: a remote service times out, or a record was changed by someone else.
`WithExceptionHandling` turns the types that you list into validation failures, so that callers can handle them as ordinary
outcomes. It is part of the `Hyperbee.Pipeline.Validation` package.

```csharp
using Hyperbee.Pipeline.Middleware;
using Hyperbee.Pipeline.Validation;

var pipeline = PipelineFactory
    .Start<string>()
    .WithExceptionHandling( config => config
        .AddException<TimeoutException>( errorcode: 504 )
        .AddException<InvalidOperationException>()
    )
    .Pipe<string, string, string>( ( ctx, arg ) => throw new TimeoutException( "The warehouse did not answer." ) )
    .Build();

var context = new PipelineContext();
await pipeline( context, "order" );

var failure = context.ValidationFailures().Single();

Console.WriteLine( context.IsError );       // False
Console.WriteLine( failure.ErrorMessage );  // TimeoutException: The warehouse did not answer.
Console.WriteLine( failure.ErrorCode );     // 504
```

It is a hook, so add it right after `Start`. A matching exception cancels the pipeline. Any other exception continues as an error.

- A type also matches the exceptions that derive from it. An exact match wins.
- The error code defaults to `-1`.

:::caution
The step must return a reference type or a nullable type. A step that returns `int` or another value type has no value to return
after the exception, and the pipeline then also records a `NullReferenceException`.
:::

:::caution
The message of the exception becomes part of the failure, and `ToResult` sends failures to the client. Do not map exceptions whose
messages reveal internals, such as those of a database driver.
:::

## Choose the HTTP Status

The error code is data for the caller. It does not set the HTTP status, and `ToResult` returns `422` for these failures. To
use the code as the status, override `GetStatusCode` in a [result mapper](../aspnetcore/result-mapper.html):

```csharp
using Hyperbee.Pipeline.AspNetCore;
using Hyperbee.Pipeline.Validation;

public class ErrorCodeResultMapper : ResultMapper
{
    public override int GetStatusCode( IValidationFailure failure )
    {
        return int.TryParse( failure.ErrorCode, out var status ) && status is >= 400 and <= 599
            ? status
            : base.GetStatusCode( failure );
    }
}
```

## Write Your Own Mapping

For more control, write the hook. This one maps a conflict to a failure type of its own, with a message that is safe to show:

```csharp
using Hyperbee.Pipeline.Validation;

public class ConcurrencyException : Exception;

public class ConflictFailure( string propertyName, string errorMessage )
    : ApplicationValidationFailure( propertyName, errorMessage );

public static class ConflictMiddleware
{
    public static IPipelineStartBuilder<TStart, TOutput> WithConflictHandling<TStart, TOutput>(
        this IPipelineStartBuilder<TStart, TOutput> builder )
    {
        return builder.HookAsync( async ( context, argument, next ) =>
        {
            try
            {
                return await next( context, argument );
            }
            catch ( ConcurrencyException )
            {
                context.FailAfter( new ConflictFailure( "Version", "The record was changed. Reload it and try again." ) );

                // Every step after this one is skipped,
                // so the unchanged argument is a safe result
                // for steps that keep the type of the value.
                return argument;
            }
        } );
    }
}
```
