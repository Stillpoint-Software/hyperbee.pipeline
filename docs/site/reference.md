---
title: Reference
description: "Look up every public type and method of the Hyperbee.Pipeline packages, by topic."
nav_order: 15
---

# Reference

These pages list the public API, with signatures and rules. To learn how to use it, start with the guides.

| Page | Package | Covers |
| ---- | ------- | ------ |
| [Builders](reference/builders.html) | `Hyperbee.Pipeline` | `Start`, `Pipe`, `Call`, conditions, loops, `WaitAll`, `Build` |
| [Middleware and Profiles](reference/middleware.html) | `Hyperbee.Pipeline` | Hooks, wraps, providers, profiles |
| [Context](reference/context.html) | `Hyperbee.Pipeline` | `IPipelineContext`, `ContextItems`, context factories |
| [Commands](reference/commands.html) | `Hyperbee.Pipeline` | Command interfaces, base classes, results |
| [Dependency Injection](reference/dependency-injection.html) | All | Registration methods |
| [Validation](reference/validation.html) | `Hyperbee.Pipeline.Validation` | Validation steps, failures, validator interfaces |
| [Authorization](reference/auth.html) | `Hyperbee.Pipeline.Auth` | Claims checks and the current user |
| [ASP.NET Core](reference/aspnetcore.html) | `Hyperbee.Pipeline.AspNetCore` | `ToResult` and `ResultMapper` |
| [Caching](reference/caching.html) | `Hyperbee.Pipeline.Caching` | Cache steps, options, serializer |
| [Test Helpers](reference/test-helpers.html) | `Hyperbee.Pipeline.TestHelpers` | The context fixture and command mocks |

## Type Parameters

The same names are used everywhere:

| Name | Meaning |
| ---- | ------- |
| `TStart` | The input of the whole pipeline. It never changes |
| `TOutput` | The value that comes out of the steps so far, and goes into the next step |
| `TNext` | The result of the step that you add |
| `TElement` | An element of a collection |

[Conventions](conventions.html) shows how they flow from step to step.

## Delegates

Every step, built pipeline, and middleware is one of these:

| Delegate | Returns | Used for |
| -------- | ------- | -------- |
| `Function<TStart, TOutput>` | `TOutput` | `Pipe`, and conditions |
| `FunctionAsync<TStart, TOutput>` | `Task<TOutput>` | `PipeAsync`, and the result of `Build` |
| `Procedure<TStart>` | `void` | `Call` |
| `ProcedureAsync<TStart>` | `Task` | `CallAsync`, and the result of `BuildAsProcedure` |
| `MiddlewareAsync<TStart, TOutput>` | `Task<TOutput>` | `HookAsync`, `WrapAsync` |

All take the context and the argument. Middleware also takes `next`. `Arg.Empty` is the input type of a pipeline that takes none.
