---
title: Getting Started
description: "Install Hyperbee.Pipeline, run your first pipeline, and learn the ideas behind steps, context, and middleware."
nav_order: 2
---

# Getting Started

Hyperbee.Pipeline builds an async function out of small, typed steps. You chain the steps with a fluent API, wrap them in
middleware, and call the result like any other function.

```csharp
var greet = PipelineFactory
    .Start<string>()
    .Pipe( ( ctx, name ) => name.Trim() )
    .Pipe( ( ctx, name ) => $"Hello {name}!" )
    .Build();

Console.WriteLine( await greet( new PipelineContext(), " Ada " ) ); // Hello Ada!
```

## In This Section

- [Installation](getting-started/installation.html): which packages to install, and the .NET versions they support.
- [Your First Pipeline](getting-started/first-pipeline.html): build, run, and extend a pipeline in a console app.
- [Core Concepts](getting-started/concepts.html): steps, context, boundaries, and middleware in one page.

## Choose a Path

- **Learn by building.** The [tutorial](tutorial.html) builds an order API, from one pipeline to a secured and tested service.
- **Solve one problem.** The topic sections, such as [Middleware](middleware.html) and [Validation](validation.html), stand on
  their own.
- **Look something up.** The [API Reference](reference.html) lists every method, by package.

## When to Use a Pipeline

Use a pipeline when:

- An operation has several async steps, and you want to test and reuse them separately.
- Many operations need the same logging, transactions, validation, or claims checks.
- You want failures and cancellation recorded in one place, and mapped to HTTP responses in one place.

Use something else when:

- **You mainly need to send requests or notifications to handlers.** [MediatR](https://github.com/LuckyPennySoftware/MediatR)
  is built for that.
- **You process a stream of items with buffering and parallel workers.** Use
  [TPL Dataflow](https://learn.microsoft.com/dotnet/standard/parallel-programming/dataflow-task-parallel-library).
- **You only need retries, timeouts, or circuit breakers.** Use [Polly](https://github.com/App-vNext/Polly).
- **The operation is one or two calls.** A plain async method is simpler.
