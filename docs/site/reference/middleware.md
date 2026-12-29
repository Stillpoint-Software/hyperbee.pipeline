---
title: Middleware and Profile Reference
description: "Signatures and rules for HookAsync, WrapAsync, middleware providers, PipelineProfile, and composed factories."
parent: Reference
nav_order: 2
---

# Middleware and Profile Reference

**Namespace:** `Hyperbee.Pipeline`

Guides: [Middleware](../middleware.html), [Pipeline Profiles](../pipeline-profiles.html)

## MiddlewareAsync

```cs
public delegate Task<TOutput> MiddlewareAsync<TStart, TOutput>( IPipelineContext context, TStart argument, FunctionAsync<TStart, TOutput> next );
```

Call `next` to run what is inside. Return its result, another result, or do not call it at all.

## HookAsync

```cs
public static IPipelineStartBuilder<TStart, TOutput> HookAsync<TStart, TOutput>(
    this IPipelineStartBuilder<TStart, TOutput> parent,
    MiddlewareAsync<object, object> functionMiddleware );

public static IPipelineStartBuilder<TStart, TOutput> HookAsync<TStart, TOutput>(
    this IPipelineStartBuilder<TStart, TOutput> parent,
    IEnumerable<MiddlewareAsync<object, object>> functionMiddleware );
```

Surrounds each statement that follows. It is available only at the start of a pipeline, before the first step. The last hook that you add is
the outermost.

## WrapAsync

```cs
public static IPipelineBuilder<TStart, TOutput> WrapAsync<TStart, TOutput>(
    this IPipelineBuilder<TStart, TOutput> parent,
    MiddlewareAsync<TStart, TOutput> pipelineMiddleware,
    string name );

public static IPipelineBuilder<TStart, TOutput> WrapAsync<TStart, TOutput>(
    this IPipelineBuilder<TStart, TOutput> parent,
    MiddlewareAsync<TStart, TOutput> pipelineMiddleware,
    Action<IPipelineContext> config = null );

public static IPipelineBuilder<TStart, TOutput> WrapAsync<TStart, TOutput>(
    this IPipelineBuilder<TStart, TOutput> parent,
    IEnumerable<MiddlewareAsync<TStart, TOutput>> pipelineMiddleware,
    Action<IPipelineContext> config = null );
```

Surrounds all the steps before it. The last wrap that you add is the outermost.

| | Hook | Wrap |
| --- | --- | --- |
| **Runs** | Once for each step | Once for each run |
| **Argument** | The input of the step, as `object` | The input of the pipeline, typed |
| **Result** | The result of the step, as `object` | The result of the steps before it, typed |
| **Place** | Before the first step | After the steps that it surrounds |

## IPipelineMiddlewareProvider

```cs
public interface IPipelineMiddlewareProvider
{
    IEnumerable<MiddlewareAsync<object, object>> Hooks { get; }
    IEnumerable<MiddlewareAsync<object, object>> Wraps { get; }
}
```

Supplies hooks and wraps for any pipeline. Pass it to `PipelineFactory.Create`, or apply it with these methods:

```cs
public static IPipelineStartBuilder<TStart, TOutput> UseHooks<TStart, TOutput>(
    this IPipelineStartBuilder<TStart, TOutput> builder,
    IPipelineMiddlewareProvider provider );

public static IPipelineBuilder<TStart, TOutput> UseWraps<TStart, TOutput>(
    this IPipelineBuilder<TStart, TOutput> builder,
    IPipelineMiddlewareProvider provider );
```

A `null` provider adds nothing. See [Middleware Providers](../middleware/providers.html).

## PipelineProfile

```cs
public abstract class PipelineProfile
{
    public virtual IPipelineStartBuilder<TStart, TStart> OnStart<TStart>( IPipelineStartBuilder<TStart, TStart> builder ) => builder;
    public virtual IPipelineBuilder<TStart, TOutput> OnBuild<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder ) => builder;
    public virtual IPipelineBuilder<TStart, TOutput> OnAuthorize<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder ) => builder;
}
```

| Method | Called | Use it for |
| ------ | ------ | ---------- |
| `OnStart` | Before the steps | Hooks, and steps that run first |
| `OnBuild` | After the steps | Wraps |
| `OnAuthorize` | After the wraps of all the profiles | Claims checks, so that they run before every wrap |

Each returns the builder. Override only what you need.

## IComposedPipelineFactory

```cs
public interface IComposedPipelineFactory
{
    FunctionAsync<TStart, TOutput> Create<TStart, TOutput>(
        Func<IPipelineStartBuilder<TStart, TStart>, IPipelineBuilder<TStart, TOutput>> configure
    );
    ProcedureAsync<TStart> CreateProcedure<TStart, TOutput>(
        Func<IPipelineStartBuilder<TStart, TStart>, IPipelineBuilder<TStart, TOutput>> configure
    );
}
```

Creates pipelines that have the middleware of its profiles. Define an interface for each combination of profiles:

```csharp
public class RetryProfile : PipelineProfile;
public class DefaultProfile : PipelineProfile;

public interface IHttpPipelineFactory : IComposedPipelineFactory;

public class HttpPipelineFactory( RetryProfile retry, DefaultProfile common )
    : ComposedPipelineFactory( retry, common ), IHttpPipelineFactory;
```

## ComposedPipelineFactory

```cs
protected ComposedPipelineFactory( params PipelineProfile[] profiles );
```

The base class of your factories. The last profile is the outermost. A `null` profile throws an exception.

Register profiles and factories with
[`AddPipelineProfile` and `AddPipelineFactory`](dependency-injection.html#profiles-and-factories).

## WithExceptionHandling

**Package:** `Hyperbee.Pipeline.Validation` · **Namespace:** `Hyperbee.Pipeline.Middleware`

```cs
public static IPipelineStartBuilder<TInput, TOutput> WithExceptionHandling<TInput, TOutput>(
    this IPipelineStartBuilder<TInput, TOutput> builder,
    Action<ExceptionHandlingConfiguration> configure );
```

A hook that turns exceptions into validation failures.

```cs
public ExceptionHandlingConfiguration AddException<TException>( int errorcode = -1 )
    where TException : Exception;
```

Maps an exception type, and the types that derive from it, to the error code of the failure. Exceptions that are not mapped are thrown on.
See [Exception Handling](../middleware/exception-handling.html).
