---
layout: default
title: Advanced Patterns
description: "Combine a logging hook, a custom step, and a retry wrap in one Hyperbee.Pipeline pipeline."
nav_order: 7
---

# Advanced Pipeline Patterns

This page demonstrates advanced usage of the Hyperbee Pipeline library, combining extension methods, middleware, and wraps for powerful and flexible pipeline composition.

## Combining Custom Middleware, Extension Methods, and a Wrap

Suppose you want to:

- Add logging to every step (middleware)
- Add a custom step via an extension method
- Use a wrap to control flow (e.g., retry on failure)

### Custom Logging Middleware

```csharp
public static class PipelineMiddleware
{
    public static IPipelineStartBuilder<TStart, TOutput> WithLogging<TStart, TOutput>(this IPipelineStartBuilder<TStart, TOutput> builder)
    {
        return builder.HookAsync(async (ctx, arg, next) =>
        {
            Console.WriteLine($"[LOG] Before: {arg}");
            var result = await next(ctx, arg);
            Console.WriteLine($"[LOG] After: {result}");
            return result;
        });
    }
}
```

### Custom Step via Extension Method

```csharp
public static class PipelineExtensions
{
    public static IPipelineBuilder<TStart, TOutput> WithCustomTransform<TStart, TOutput>(
        this IPipelineBuilder<TStart, TOutput> builder, Func<TOutput, TOutput> transform)
    {
        return builder.Pipe((ctx, arg) => transform(arg));
    }
}
```

### Custom Retry Wrap

The binder types are internal to the library, so control flow is customized with middleware instead.
`WrapAsync` passes the wrapped steps to your middleware as `next`, and the middleware may call `next`
more than once. Exceptions from the wrapped steps reach the middleware; the pipeline only records them
on the context at the `Build()` boundary.

```csharp
public static class RetryExtensions
{
    public static IPipelineBuilder<TStart, TOutput> WithRetry<TStart, TOutput>(
        this IPipelineBuilder<TStart, TOutput> builder, int maxRetries = 3)
    {
        return builder.WrapAsync(async (ctx, arg, next) =>
        {
            var attempt = 0;
            while (true)
            {
                try { return await next(ctx, arg); }
                catch when (++attempt < maxRetries) { }
            }
        });
    }
}
```

### Usage Example

```csharp
var attempts = 0;

var pipeline = PipelineFactory
    .Start<string>()
    .WithLogging()
    .Pipe((ctx, arg) => arg + " step1")
    .WithCustomTransform(s => s.ToUpper())
    .Pipe((ctx, arg) => ++attempts < 3 ? throw new InvalidOperationException("transient") : arg + " step2")
    .WithRetry(3)  // retries every step before it, up to 3 attempts
    .Build();

var result = await pipeline(new PipelineContext(), "input"); // "INPUT STEP1 step2" after 3 attempts
```

This example demonstrates how to combine middleware, extension methods, and a wrap for advanced scenarios.

---

For more, see [Extending Pipelines](extending.html) and [Middleware](middleware.html).
