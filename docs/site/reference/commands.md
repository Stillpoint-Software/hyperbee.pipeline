---
title: Command Reference
description: "Members of ICommandFunction, ICommandProcedure, their base classes, CommandResult, and CommandException."
parent: Reference
nav_order: 4
---

# Command Reference

**Namespace:** `Hyperbee.Pipeline.Commands`

Guide: [Commands](../command-pattern.html)

## Choose a Base Class

| Base class | Interface | Input | Output | Finish with |
| ---------- | --------- | ----- | ------ | ----------- |
| `CommandFunction<TStart, TOutput>` | `ICommandFunction<TStart, TOutput>` | Yes | Yes | `Build()` |
| `CommandFunction<TOutput>` | `ICommandFunction<TOutput>` | No | Yes | `Build()` |
| `CommandProcedure<TStart>` | `ICommandProcedure<TStart>` | Yes | No | `BuildAsProcedure()` |

## ICommandFunction

```cs
public interface ICommandFunction<in TStart, TOutput> : ICommand
{
    FunctionAsync<TStart, TOutput> PipelineFunction { get; }
    Task<CommandResult<TOutput>> ExecuteAsync( CancellationToken cancellation = default );
    Task<CommandResult<TOutput>> ExecuteAsync( TStart argument, CancellationToken cancellation = default );
}
```

```cs
public interface ICommandFunction<TOutput> : ICommand
{
    FunctionAsync<Arg.Empty, TOutput> PipelineFunction { get; }
    Task<CommandResult<TOutput>> ExecuteAsync( CancellationToken cancellation = default );
}
```

## ICommandProcedure

```cs
public interface ICommandProcedure<in TStart> : ICommand
{
    ProcedureAsync<TStart> PipelineFunction { get; }
    Task<CommandResult> ExecuteAsync( CancellationToken cancellation = default );
    Task<CommandResult> ExecuteAsync( TStart argument, CancellationToken cancellation = default );
}
```

| Member | Description |
| ------ | ----------- |
| `ExecuteAsync` | Creates a context, runs the pipeline, and returns both the context and the result. Does not throw when a step does |
| `PipelineFunction` | The built pipeline. Used to [compose](../commands/composing.html) commands |

`ExecuteAsync` without an argument passes `default( TStart )`.

## Base Class Members

| Member | Description |
| ------ | ----------- |
| `CreatePipeline()` | Abstract. Return the built pipeline. Called once for each instance, on first use |
| `Logger` | The logger from the constructor. It is also `context.Logger` |
| `ExecuteAsync` | Virtual |

The constructors take an `IPipelineContextFactory` and an `ILogger`.

## CommandResult

| Member | On | Description |
| ------ | -- | ----------- |
| `Context` | `CommandResult` | The context of the run, with the outcome |
| `CommandType` | `CommandResult` | The type of the command |
| `Result` | `CommandResult<TOutput>` | The result. The default of the type when the run did not succeed |

Both can be deconstructed: `var (context, result) = await command.ExecuteAsync( input );`

See [Command Results](../commands/results.html).

## CommandException

Thrown by [`ToResult`](aspnetcore.html#toresult) when a result mapper returns `null` for an exception. `InnerException` is the original.

## CommandScanner

Finds the command types in an assembly. `AddPipelineCommands` uses it. You need it only to register commands in some other way:

```csharp
using Hyperbee.Pipeline.Commands;

foreach ( var result in CommandScanner.FindCommandsInAssemblyContaining<Program>() )
    services.AddTransient( result.InterfaceType, result.CommandType );
```
