---
title: Installation
description: "Install the Hyperbee.Pipeline packages you need, and check which .NET versions each one supports."
parent: Getting Started
nav_order: 1
---

# Installation

Start with the core package. It has the builders, middleware, commands, and dependency injection:

```bash
dotnet add package Hyperbee.Pipeline
```

## Packages

Add the others when you need them. Each one brings in the core package.

| Package | Add it to |
| ------- | --------- |
| `Hyperbee.Pipeline` | Build pipelines, middleware, profiles, and commands |
| `Hyperbee.Pipeline.Validation.FluentValidation` | Validate with [FluentValidation](https://docs.fluentvalidation.net/). Includes the package below |
| `Hyperbee.Pipeline.Validation` | Validate with your own validators, or without a framework |
| `Hyperbee.Pipeline.AspNetCore` | Turn command results into HTTP responses |
| `Hyperbee.Pipeline.Auth` | Check the claims of the current user |
| `Hyperbee.Pipeline.Caching` | Cache the result of steps in memory or in a distributed cache |
| `Hyperbee.Pipeline.TestHelpers` | Test commands, in your test project |

Keep the packages on the same version.

## Supported Frameworks

| Package | Targets |
| ------- | ------- |
| `Hyperbee.Pipeline`, `.Validation`, `.Validation.FluentValidation`, `.Caching`, `.TestHelpers` | `net11.0`, `net10.0`, `netstandard2.1` |
| `Hyperbee.Pipeline.AspNetCore`, `.Auth` | `net11.0`, `net10.0`, `net9.0`, `net8.0` |

A `net8.0` or `net9.0` project uses the `netstandard2.1` build of the first group. On `netstandard2.1`, the validation adapter
and the test helpers depend on FluentValidation 11.12. On `net10.0` and later they use FluentValidation 12.

## Namespaces

Most code needs these two:

```csharp
using Hyperbee.Pipeline;          // PipelineFactory and the builder methods
using Hyperbee.Pipeline.Context;  // PipelineContext and IPipelineContextFactory
```

These cover the rest:

| Namespace | Contains |
| --------- | -------- |
| `Hyperbee.Pipeline.Commands` | `CommandFunction`, `CommandProcedure`, `CommandResult` |
| `Hyperbee.Pipeline.Validation` | `ValidateAsync`, `FailAfter`, and the failure types |
| `Hyperbee.Pipeline.Validation.FluentValidation` | `UseFluentValidation` |
| `Hyperbee.Pipeline.Middleware` | `WithExceptionHandling` |
| `Hyperbee.Pipeline.AspNetCore` | `ResultMapper` |
| `Hyperbee.Pipeline.AspNetCore.Extensions` | `ToResult`, `ToFileResult`, `WithHeader`, `WithNoContent` |
| `Hyperbee.Pipeline.Auth` | `RequireAuth`, `WithAuth`, `PipeIfClaim` |
| `Hyperbee.Pipeline.Caching` | `PipeCacheAsync`, `PipeDistributedCacheAsync` |
| `Hyperbee.Pipeline.TestHelpers` | `PipelineContextFactoryFixture`, `CommandResultHelpers` |

## Upgrading from 2.x

Version 3.0 replaced the `net8.0` and `net9.0` builds of the first group with `netstandard2.1`. Applications only need a
rebuild. A library that was compiled against a 2.x `net8.0` build and sets an `init` property, such as
`new PipelineContext { HaltOnError = false }`, throws `MissingMethodException` until it is rebuilt against 3.0.
