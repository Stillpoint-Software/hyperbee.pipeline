---
layout: default
title: Async pipelines for .NET
description: "Build composable async pipelines in .NET with middleware, conditional flow, validation, caching, claims checks, and dependency injection."
nav_order: 1
tableOfContents: false
hero:
  title: Composable async pipelines for .NET
  tagline: Chain typed steps with a fluent API, wrap them in middleware, and run the result as one async function.
  image:
    alt: Hyperbee logo
    light: ../starlight/src/assets/hyperbee-light.svg
    dark: ../starlight/src/assets/hyperbee-dark.svg
  actions:
    - text: Get started
      link: getting-started.html
      icon: right-arrow
    - text: View on GitHub
      link: https://github.com/Stillpoint-Software/hyperbee.pipeline
      icon: external
      variant: minimal
---

```bash
dotnet add package Hyperbee.Pipeline
```

```csharp
using Hyperbee.Pipeline;
using Hyperbee.Pipeline.Context;

var greet = PipelineFactory
    .Start<string>()
    .Pipe( ( ctx, name ) => name.Trim() )
    .PipeIf( ( ctx, name ) => name.Length == 0, builder => builder
        .Pipe( ( ctx, name ) => "stranger" )
    )
    .Pipe( ( ctx, name ) => $"Hello {name}!" )
    .Build();

Console.WriteLine( await greet( new PipelineContext(), " Ada " ) ); // Hello Ada!
Console.WriteLine( await greet( new PipelineContext(), " " ) );     // Hello stranger!
```

## Start Here

<div class="hb-cards">
<div>

### Getting Started

Install the packages, run a pipeline, and learn the ideas behind it.

[Get started](getting-started.html)

</div>
<div>

### Tutorial

Build an order API in seven parts, from one pipeline to a secured, traced, and tested service.

[Start the tutorial](tutorial.html)

</div>
<div>

### Building Pipelines

Transform values, branch, loop, run steps in parallel, stop early, and handle errors.

[Read the guides](syntax.html)

</div>
<div>

### API Reference

Every method, option, and type, by package.

[Open the reference](reference.html)

</div>
</div>

## Add What Your Application Needs

| Topic | What it covers |
| ----- | -------------- |
| [Middleware](middleware.html) | Hooks, wraps, providers, retries, transactions, and exception mapping |
| [Pipeline Profiles](pipeline-profiles.html) | Different middleware for each kind of command |
| [Commands](command-pattern.html) | Injectable classes around pipelines, and how to compose them |
| [Dependency Injection](dependency-injection.html) | Registration, lifetimes, and the services that a pipeline can use |
| [Validation](validation.html) | FluentValidation, your own validators, and typed failures |
| [Security](security.html) | Claims checks that run before everything else |
| [Caching](caching.html) | Memory and distributed caches for steps |
| [Telemetry](telemetry.html) | Logs, traces, and metrics with OpenTelemetry |
| [ASP.NET Core](aspnetcore.html) | HTTP responses from command results |
| [Testing](testing.html) | Test commands with their validators and middleware |
| [Extending](extending.html) | Steps and middleware of your own |

## Why Use Pipelines

Web frameworks give you middleware up to the edge of your endpoint. Behind it, each operation is on its own: logging,
transactions, validation, and permission checks get repeated in every service method, a little differently each time.

Hyperbee.Pipeline extends the middleware model into your application code.

- **Operations read as a list of steps.** Each step does one thing, and can be tested and reused.
- **Shared behavior is defined once.** Commands choose the middleware for their kind, and cannot forget part of it.
- **Outcomes are data.** Errors, validation failures, and cancellation are recorded on a context, and mapped to a response in
  one place.
- **Everything is a function.** A pipeline can be a step in another pipeline, without adapters.

This matters most where boundaries and accountability are strict, such as healthcare, finance, and auditing.

## Contributing

We welcome contributions. See the
[Contributing Guide](https://github.com/Stillpoint-Software/.github/blob/main/.github/CONTRIBUTING.md).

This site is built with [Starlight](https://starlight.astro.build/).
