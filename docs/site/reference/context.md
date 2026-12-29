---
title: Context Reference
description: "Members of IPipelineContext, PipelineContext, ContextItems, and the context factory."
parent: Reference
nav_order: 3
---

# Context Reference

**Namespace:** `Hyperbee.Pipeline.Context`

Guide: [The Context](../syntax/context.html)

## IPipelineContext

### Outcome

| Member | Type | Description |
| ------ | ---- | ----------- |
| `Success` | `bool` | No error and not canceled |
| `IsError` | `bool` | An exception was recorded |
| `Exception` | `Exception` | The recorded exception, or `null` |
| `FailedStep` | `string` | The path to the step that the exception came from, such as `PriceCommand > LoadPriceAsync`, or `null` |
| `IsCanceled` | `bool` | The pipeline was stopped, by a step or by the caller's token |
| `HasCancellationValue` | `bool` | A step stopped the pipeline with a value |
| `CancellationValue` | `object` | That value |

`Success` says nothing about validation when failures were
[recorded without stopping](../validation/failures.html#record-a-failure-and-continue). Check `IsValid()` too.

### Control

| Member | Description |
| ------ | ----------- |
| `CancelAfter()` | Stops the pipeline after the current step. The result is that of the step |
| `CancelAfter( value )` | Stops the pipeline after the current step, with this value as the result. Can be called once per run |
| `ThrowIfError()` | Throws the recorded exception, if there is one |
| `Clone( throws )` | Returns a context with the same items, services, and logger, and an outcome of its own |

### Data and Services

| Member | Type | Description |
| ------ | ---- | ----------- |
| `Items` | `ContextItems` | Data that the steps of this run share |
| `ServiceProvider` | `IServiceProvider` | The services that the context can resolve. Can be `null` |
| `Logger` | `ILogger` | The logger of this run. Can be `null` |
| `CancellationToken` | `CancellationToken` | Pass it to everything that you await |

### Current Step

| Member | Type | Description |
| ------ | ---- | ----------- |
| `Name` | `string` | The name of the current step. `null` for a branch of `WaitAll` |
| `Id` | `int` | The number of the current step in this run |

### Settings

| Member | Type | Description |
| ------ | ---- | ----------- |
| `HaltOnError` | `bool` | Skip the remaining steps after an error. The default is `true` |
| `Throws` | `bool` | The pipeline throws exceptions as well as recording them. The default is `false` |

## PipelineContext

The implementation. Create one yourself when you have no container:

```csharp
var context = new PipelineContext( CancellationToken.None )
{
    Logger = logger,
    HaltOnError = true
};
```

Use one context for each run. A context that holds an error keeps it.

## ContextItems

| Method | Description |
| ------ | ----------- |
| `SetValue<T>( key, value )` | Stores a value |
| `TryGetValue<T>( key, out value )` | Gets a value. Returns `false` if the key is missing |
| `Contains( key )` | Tells whether the key exists |

Branches of `WaitAll` and composed commands share the items of the outer context.

## IPipelineContextFactory

```cs
public interface IPipelineContextFactory
{
    IPipelineContext Create( ILogger logger, CancellationToken cancellation = default );
}
```

Creates a context for each run. Commands take it in their constructor. [`AddPipeline`](dependency-injection.html#addpipeline) registers it.

## PipelineContextFactory

```cs
public static IPipelineContextFactory CreateFactory(
    IServiceProvider serviceProvider = null,
    bool resetFactory = false,
    PipelineOptions options = null );
```

Creates the factory of the process, and returns the existing one if there is one already. Set `resetFactory` to replace it, for example in
tests. `PipelineContextFactory.Instance` is the current one. See
[One factory per process](../dependency-injection.html#one-factory-per-process).
