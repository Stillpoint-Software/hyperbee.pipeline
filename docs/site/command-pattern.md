---
title: Commands
description: "Write injectable commands around pipelines with CommandFunction and CommandProcedure, register them, and run them."
nav_order: 6
---

# Commands

A command is an injectable class that owns one pipeline. It gives an operation of your application a name, an interface, and a
constructor for its dependencies.

| Interface | Base class | Input | Output |
| --------- | ---------- | ----- | ------ |
| `ICommandFunction<TStart, TOutput>` | `CommandFunction<TStart, TOutput>` | Yes | Yes |
| `ICommandFunction<TOutput>` | `CommandFunction<TOutput>` | No | Yes |
| `ICommandProcedure<TStart>` | `CommandProcedure<TStart>` | Yes | No |

## Write a Command

Define an interface that extends one of the command interfaces, and a class that extends the matching base class. Build the pipeline
in `CreatePipeline`:

```csharp
public interface IShipOrderCommand : ICommandFunction<Guid, string>;

public class ShipOrderCommand(
    IOrderStore store,
    IPipelineContextFactory pipelineContextFactory,
    ILogger<ShipOrderCommand> logger
) : CommandFunction<Guid, string>( pipelineContextFactory, logger ), IShipOrderCommand
{
    protected override FunctionAsync<Guid, string> CreatePipeline()
    {
        return PipelineFactory
            .Start<Guid>()
            .PipeAsync( LoadOrderAsync )
            .Pipe( CreateLabel )
            .Build();
    }

    private async Task<Order> LoadOrderAsync( IPipelineContext context, Guid id )
    {
        return await store.FindAsync( id, context.CancellationToken );
    }

    private static string CreateLabel( IPipelineContext context, Order order )
    {
        return $"SHIP-{order.Id:N}";
    }
}
```

The base class takes two arguments. The context factory creates a context for each run, and the logger becomes `context.Logger`.

The interface of your own, `IShipOrderCommand`, keeps two commands with the same types apart. It also gives you something short to
inject and to substitute in tests.

### Without Input

```csharp
public interface IGetVersionCommand : ICommandFunction<string>;

public class GetVersionCommand( IPipelineContextFactory pipelineContextFactory, ILogger<GetVersionCommand> logger )
    : CommandFunction<string>( pipelineContextFactory, logger ), IGetVersionCommand
{
    protected override FunctionAsync<Arg.Empty, string> CreatePipeline()
    {
        return PipelineFactory
            .Start()
            .Pipe( ( ctx, _ ) => "1.0" )
            .Build();
    }
}
```

### Without Output

```csharp
public interface ISendReceiptCommand : ICommandProcedure<Order>;

public class SendReceiptCommand( IPipelineContextFactory pipelineContextFactory, ILogger<SendReceiptCommand> logger )
    : CommandProcedure<Order>( pipelineContextFactory, logger ), ISendReceiptCommand
{
    protected override ProcedureAsync<Order> CreatePipeline()
    {
        return PipelineFactory
            .Start<Order>()
            .CallAsync( SendAsync )
            .BuildAsProcedure();
    }

    private static Task SendAsync( IPipelineContext context, Order order )
    {
        return Task.CompletedTask; // send an email
    }
}
```

## Register Commands

`AddPipelineCommands` finds the public commands in an assembly, and registers each one under its interfaces:

```csharp
services.AddPipeline( includeAllServices: true );
services.AddPipelineCommands();
```

See [Dependency Injection](dependency-injection.html#register-commands) for other assemblies, lifetimes, and filters.

## Run a Command

`ExecuteAsync` creates a context, runs the pipeline, and returns a `CommandResult`:

```csharp
public class ShippingJob( IShipOrderCommand shipOrder )
{
    public async Task<string> RunAsync( Guid orderId, CancellationToken cancellation )
    {
        var (context, label) = await shipOrder.ExecuteAsync( orderId, cancellation );

        context.ThrowIfError();

        return label;
    }
}
```

`ExecuteAsync` does not throw when a step fails. See [Results and Errors](commands/results.html) for what to do with the outcome.

## The Pipeline Is Built Once

A command builds its pipeline on first use, and keeps it for as long as the instance lives. Two things follow:

- Do not keep the state of a run in fields of the command. If the command is a singleton, runs share them. Use the pipeline's value,
  or [`context.Items`](syntax/context.html#share-data-between-steps).
- Decisions that differ per run belong in a step or a condition. Code in `CreatePipeline` itself runs once.

## Composing Commands into Pipelines

A command can be a step in the pipeline of another one:

```csharp
public class FulfillmentPipeline( IShipOrderCommand shipOrder )
{
    public FunctionAsync<Order, string> Create()
    {
        return PipelineFactory
            .Start<Order>()
            .Pipe( ( ctx, order ) => order.Id )
            .PipeAsync( shipOrder )
            .Build();
    }
}
```

See [Composing Commands](commands/composing.html).

## Halt-on-Error and the Boundary Model

Running a command returns a result and never throws because of a failed step. Inside it, an error halts the pipeline, including an
error in a composed command. [Error Handling](syntax/error-handling.html) explains both, and how to change them.

## In This Section

- [Composing Commands](commands/composing.html)
- [Results and Errors](commands/results.html)
