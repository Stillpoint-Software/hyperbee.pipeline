---
layout: default
title: Extending Pipelines
description: "Add your own pipeline steps with extension methods, and see when a wrap or a binder is the right tool."
nav_order: 6
---

# Extending Pipelines

The preferred way to extend pipeline functionality is by writing extension methods. This approach is simple, type-safe, and leverages C#'s strengths. The binder types are internal to the library, so custom control flow in an application is written as [middleware](middleware.html). Create a new binder only when you contribute a new control flow or block structure to the library itself.

## Understanding the Generic Parameters

Before writing extensions, it helps to understand the type parameter conventions (see [Conventions](conventions.html) for full details):

- **`TStart`** -- the invariant input type, set once at `PipelineFactory.Start<TStart>()` and threaded through the entire pipeline.
- **`TOutput`** -- the output type of the current step; this is what your extension receives.
- **`TNext`** -- the output type of the step your extension produces (if it transforms the type).

When writing an extension method, your method signature will typically follow one of these patterns:

```csharp
// Type-preserving extension (e.g., logging, validation, side effects)
public static IPipelineBuilder<TStart, TOutput> WithFoo<TStart, TOutput>(
    this IPipelineBuilder<TStart, TOutput> builder) { ... }

// Type-transforming extension
public static IPipelineBuilder<TStart, TNext> WithBar<TStart, TOutput, TNext>(
    this IPipelineBuilder<TStart, TOutput> builder) { ... }

// Start-only extension (e.g., hooks that must come before pipeline steps)
public static IPipelineStartBuilder<TStart, TOutput> WithBaz<TStart, TOutput>(
    this IPipelineStartBuilder<TStart, TOutput> builder) { ... }
```

## Extending with Extension Methods

Extension methods allow you to add new pipeline steps, middleware, or behaviors without modifying the core pipeline code. Place extension methods in well-named static classes (e.g., `PipelineExtensions`, `PipelineMiddleware`) for discoverability.

### Example: Adding a Custom Step

```csharp
public static class PipelineExtensions
{
    // TStart and TOutput are inferred by the compiler from the builder's type
    public static IPipelineBuilder<TStart, TOutput> WithCustomStep<TStart, TOutput>(
        this IPipelineBuilder<TStart, TOutput> builder)
    {
        return builder.Pipe((ctx, arg) =>
        {
            // custom logic using arg (typed as TOutput)
            return arg;
        });
    }
}
```

- Extension methods should be generic and type-safe where possible.
- The compiler infers `TStart` and `TOutput` from the builder -- callers never need to specify them.
- Provide usage examples in the documentation.

## When to Create a Binder

Binders are for contributors to Hyperbee.Pipeline. `Binder<TStart, TOutput>` and its subclasses are `internal`, so code outside the library cannot inherit from them.

In an application, use `WrapAsync` to control whether, when, and how often the earlier steps run. See the [custom retry wrap](advanced-patterns.html#custom-retry-wrap) for an example.

Within the library, a new control flow (e.g., conditional, loop, parallel execution) or a new block structure may need a custom binder.

Custom binders inherit from `Binder<TStart, TOutput>` (or one of its subclasses) and implement a `Bind` method that composes a new `FunctionAsync<TStart, TNext>`. The binder receives the accumulated pipeline function via its constructor and wraps it with new behavior:

```
Binder<TStart, TOutput> receives: FunctionAsync<TStart, TOutput> (the pipeline so far)
Bind method produces:              FunctionAsync<TStart, TNext>   (the extended pipeline)
```

### Example: Custom Binder for Random Skip

Suppose you want to add a pipeline step that randomly skips the next step in the pipeline, just for demonstration. The binder decides whether the next step runs.

```csharp
internal class RandomSkipBinder<TStart, TOutput> : Binder<TStart, TOutput>
{
    private readonly Random _random = new();

    public RandomSkipBinder(FunctionAsync<TStart, TOutput> function, Action<IPipelineContext> configure = null)
        : base(function, configure) { }

    // Bind returns FunctionAsync<TStart, TOutput> -- same types because
    // this binder either runs the next step or skips it (no type transformation)
    public FunctionAsync<TStart, TOutput> Bind(FunctionAsync<TOutput, TOutput> next)
    {
        return async (context, argument) =>
        {
            // Run the pipeline so far
            var (result, canceled) = await ProcessPipelineAsync(context, argument);

            // 50% chance to skip the next step and just return the current result
            if (canceled || _random.NextDouble() < 0.5)
                return result;

            // Otherwise, continue as normal
            return await next(context, result);
        };
    }
}
```

You would then integrate this binder into your pipeline using a builder or extension method. This example is intentionally whimsical, but it shows how a binder controls execution flow.

## Best Practices

- Prefer extension methods for most customizations.
- Group middleware that a kind of command needs in a [pipeline profile](pipeline-profiles.html) to reuse it across commands.
- Use binders only for structural changes to pipeline flow inside the library.
- Follow the generic type parameter naming conventions described in [Conventions](conventions.html).
- Keep extension methods and binders well-documented and tested.

---

For more information, see the [conventions](conventions.html) and [middleware](middleware.html) documentation.
