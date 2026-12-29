---
title: Core Concepts
description: "The ideas behind Hyperbee.Pipeline: steps, type flow, the context, boundaries, hooks and wraps, and commands."
parent: Getting Started
nav_order: 3
---

# Core Concepts

## A Pipeline Is a Function

A pipeline is an async function made of steps. `PipelineFactory.Start<TStart>()` begins one, each method adds a step, and
`Build()` returns the finished function:

```cs
public delegate Task<TOutput> FunctionAsync<in TStart, TOutput>( IPipelineContext context, TStart argument = default );
```

Because a pipeline is only a function, a pipeline can be a step in another pipeline.

## Types Flow Through Steps

`TStart` is the type that the pipeline receives. It never changes. `TOutput` is the type of the current value, and changes with
each step that transforms it:

```csharp
var length = PipelineFactory
    .Start<string>()                          // TStart = string, TOutput = string
    .Pipe( ( ctx, arg ) => arg.Length )       // TStart = string, TOutput = int
    .Call( ( ctx, arg ) => { /* log it */ } ) // TStart = string, TOutput = int
    .Pipe( ( ctx, arg ) => $"{arg} chars" )   // TStart = string, TOutput = string
    .Build();                                 // FunctionAsync<string, string>
```

There are two families of steps:

- **Pipe** steps return a new value.
- **Call** steps run for their side effects, and keep the value.

## The Context Is the State of One Run

Every run gets its own `IPipelineContext`. The context carries:

- The **cancellation token**, and a way to stop the pipeline early.
- The **outcome**: `Success`, `IsError`, `IsCanceled`, and `Exception`.
- **Services**, a **logger**, and an **items** collection to share data between steps.

Create a new context for each run. A context that recorded an error or a cancellation keeps it, and the next run with it would
stop at once. See [The Context](../syntax/context.html).

## The Boundary Returns, It Does Not Throw

The function that `Build` returns is a boundary. An exception inside it is caught and recorded on the context, and the caller
gets the default value back.

Between steps, the pipeline halts. When a step fails, the steps after it do not run. The same applies when a step cancels, or
when validation fails. See [Error Handling](../syntax/error-handling.html).

## Middleware Surrounds Steps

Middleware is a function that receives `next` and decides when, whether, and how often to call it. There are two kinds:

| | Hook | Wrap |
| --- | --- | --- |
| **Surrounds** | Each step, one at a time | All the steps before it, as a group |
| **Where** | Right after `Start` | After the steps that it surrounds |
| **Good for** | Step logging and timing, exception mapping | Transactions, retries, tracing, claims checks |

```text
Start ─ WithLogging (hook) ─ step A ─ step B ─ WithTransaction (wrap) ─ Build

begin transaction
    log begin  →  step A  →  log end
    log begin  →  step B  →  log end
commit transaction
```

See [Middleware](../middleware.html).

## Commands Make Pipelines Injectable

A command is a class that owns one pipeline. It takes its dependencies through its constructor, creates the context for each run,
and returns a `CommandResult` with the value and the context. Applications usually work with commands, and pipelines are what
the commands are made of. See [Commands](../command-pattern.html).

## Profiles Decide Which Middleware a Command Gets

As an application grows, its commands fall into kinds: some need a transaction, some call other services, and some need a
particular permission. A profile names the middleware for one kind, and a command chooses its profiles by the pipeline
factory that it injects. See [Pipeline Profiles](../pipeline-profiles.html).
