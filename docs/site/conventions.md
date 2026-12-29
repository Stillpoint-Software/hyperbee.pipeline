---
title: Conventions
description: "How types flow through a pipeline, what the type parameters mean, and how builders and binders work inside the library."
parent: Extending Pipelines
nav_order: 2
---

# Conventions

This page explains the design of the library: its names, its types, and what happens when you add a step. Read it if you write extensions,
or if you want to contribute.

## Type Parameters

| Parameter | Meaning |
| --------- | ------- |
| `TStart` | The input of the pipeline. It stays the same from the first step to the last |
| `TOutput` | The value after the steps so far |
| `TNext` | The value after the step that is being added |
| `TElement` | An element of a collection, in `ForEach` and `Reduce` |
| `TArgument` | The input of a nested block, which can differ from `TOutput` |

### How Types Flow

| Step | Builder after the step | The step itself |
| ---- | ---------------------- | --------------- |
| `Start<string>()` | `IPipelineStartBuilder<string, string>` | |
| `.Pipe( ( ctx, s ) => int.Parse( s ) )` | `IPipelineBuilder<string, int>` | `Function<string, int>` |
| `.Pipe( ( ctx, n ) => n * 2.5 )` | `IPipelineBuilder<string, double>` | `Function<int, double>` |
| `.Pipe( ( ctx, d ) => $"{d}" )` | `IPipelineBuilder<string, string>` | `Function<double, string>` |
| `.Build()` | `FunctionAsync<string, string>` | |

`TStart` remains `string`, while `TOutput` changes with each step.

### TStart in Delegates

The delegates name their first parameter `TStart` as well, even when they are a step in the middle:

```cs
public delegate Task<TOutput> FunctionAsync<in TStart, TOutput>( IPipelineContext context, TStart argument = default );
```

This is on purpose. A step has the same shape as a whole pipeline, so `TStart` means the start of this function, whichever it is. It is
also why a built pipeline can be a step of another one.

## Builder Interfaces

| Interface | Methods | After |
| --------- | ------- | ----- |
| `IPipelineStartBuilder` | Hooks, and everything below | `Start` |
| `IPipelineBuilder` | Steps, and wraps | The first step |
| `IPipelineFinalBuilder` | `Build`, `BuildAsProcedure` | |

This is how the compiler prevents a hook after a step.

## Types in Middleware

| | Type | Why |
| --- | --- | --- |
| Hook | `MiddlewareAsync<object, object>` | One hook surrounds many steps, each with its own types |
| Wrap | `MiddlewareAsync<TStart, TOutput>` | A wrap surrounds one known pipeline |
| Provider | `MiddlewareAsync<object, object>` | It must fit any pipeline |

## The Theory

With `TStart` fixed, the builder is a [monad](https://en.wikipedia.org/wiki/Monad_(functional_programming)) over its second type
parameter:

| Operation | In the library |
| --------- | -------------- |
| `return` | `PipelineFactory.Start<TStart>()` |
| `bind` | `Pipe` |

Each step is a function from `A` to `Task<B>`, and `Pipe` composes two of them. You do not need any of this to use the library. In
practice it means that you can split a chain at any point, or nest a part of it, and get the same result.

## Inside the Library

This part is for contributors. The types here are `internal`.

A **builder** is the public method, such as `Pipe`. It creates a **binder**, which takes the function for the steps so far and returns a new
one that also runs the next step:

```text
steps so far     FunctionAsync<TStart, TOutput>
next step        FunctionAsync<TOutput, TNext>
Bind returns     FunctionAsync<TStart, TNext>
```

All binders derive from three base classes:

```text
Binder                      runs the steps so far, and stops after an error or a cancellation
├── StatementBinder         runs one function, with hooks
│   ├── PipeStatementBinder
│   └── CallStatementBinder
└── BlockBinder             runs a nested pipeline
    ├── PipeBlockBinder
    ├── CallBlockBinder
    ├── ForEachBlockBinder
    ├── ReduceBlockBinder
    └── ConditionalBlockBinder
        ├── PipeIfBlockBinder
        ├── CallIfBlockBinder
        └── WaitAllBlockBinder
```

`HookBinder` and `WrapBinder` compose middleware, and stand alone.

### Add a New Kind of Step

1. Try an [extension method](extending.html) or a wrap first. Most ideas need no change to the library.
2. Derive a binder from the base class that fits, and keep it `internal`.
3. Add the public extension method, with XML comments, in the `Builders` folder. Offer `inheritMiddleware` if the step takes a nested
   builder.
4. Use the type parameter names above.
5. Test it with an error, a cancellation, and a hook, and not only with a success.
6. Add it to the guides and to the [Builder Reference](reference/builders.html).
