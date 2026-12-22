---
layout: default
title: Pipeline Profiles
nav_order: 5
---

# Pipeline Profiles

A [middleware provider](middleware.md#middleware-provider) applies the same middleware to every pipeline that uses it.
When some commands need different middleware than others, you can use a `PipelineProfile` to define each concern in one
place, and a pipeline factory to combine the profiles that a group of commands needs.

See [Middleware](middleware.md) for an introduction to hooks and wraps, and for the `WithLogging` hook used here.

## Defining a Profile

Extend `PipelineProfile` and override `OnStart` to add hooks, or `OnBuild` to add wraps. Profiles use the same builder
extensions as any other pipeline, and can take dependencies from DI:

```csharp
public class LoggingProfile : PipelineProfile
{
    public override IPipelineStartBuilder<TStart, TStart> OnStart<TStart>( IPipelineStartBuilder<TStart, TStart> builder )
    {
        return builder.WithLogging();
    }
}

public class EventsProfile( IEventPublisher events ) : PipelineProfile
{
    public override IPipelineBuilder<TStart, TOutput> OnBuild<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder )
    {
        return builder.WithEvents( events );
    }
}

public class TransactionProfile( IUnitOfWork unitOfWork ) : PipelineProfile
{
    public override IPipelineBuilder<TStart, TOutput> OnBuild<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder )
    {
        return builder.WithTransaction( unitOfWork );
    }
}
```

## Defining a Pipeline Factory

Extend `ComposedPipelineFactory` and pass it the profiles to apply. The first profile is the outermost:

```csharp
public interface IWritePipelineFactory : IPipelineFactory;

public class WritePipelineFactory( LoggingProfile logging, EventsProfile events, TransactionProfile transaction )
    : ComposedPipelineFactory( logging, events, transaction ), IWritePipelineFactory;
```

Register the profiles and the factory with DI:

```csharp
services.AddScoped<LoggingProfile>();
services.AddScoped<EventsProfile>();
services.AddScoped<TransactionProfile>();
services.AddScoped<IWritePipelineFactory, WritePipelineFactory>();
```

Prefer constructor injection for the dependencies of a profile. With `includeAllServices: true`, `context.ServiceProvider`
is the root container, so it should not be used to resolve scoped services.

## Using a Pipeline Factory

Inject the factory into a command and use its `Create` method. It applies the hooks from each profile after `Start`
and the wraps before `Build` automatically:

```csharp
public class CreateOrderCommand(
    IWritePipelineFactory pipelines,
    IPipelineContextFactory pipelineContextFactory,
    ILogger<CreateOrderCommand> logger
) : CommandFunction<CreateOrder, Order>( pipelineContextFactory, logger ), ICreateOrderCommand
{
    protected override FunctionAsync<CreateOrder, Order> CreatePipeline()
    {
        return pipelines.Create<CreateOrder, Order>( builder =>
            builder
                .Pipe( BuildOrder )
                .CallAsync( SaveOrderAsync )
        );
    }

    // ... step methods
}
```

This is equivalent to injecting `IUnitOfWork` and `IEventPublisher` into the command and adding the middleware manually:

```csharp
return PipelineFactory
    .Start<CreateOrder>()
    .WithLogging()
    .Pipe( BuildOrder )
    .CallAsync( SaveOrderAsync )
    .WithTransaction( unitOfWork )
    .WithEvents( events )
    .Build();
```

_order of execution:_

```
begin transaction
log, BuildOrder
log, SaveOrderAsync
commit transaction
publish event
```

The event is published after the transaction commits because `events` is listed before `transaction`, which makes it the
outer wrap. For a `CommandProcedure`, use `CreateProcedure` instead of `Create`.

:warning: Hooks always run inside wraps, whatever the order of the profiles. The order only applies among hooks and
among wraps.

## Replacing a Profile per Environment

Replace a profile by registering a derived class. Commands and factories do not change:

```csharp
if ( builder.Environment.IsDevelopment() )
    services.AddScoped<EventsProfile, LocalEventsProfile>();
```

To add behavior in only some environments, include a profile that does nothing by default in the factory, and replace it
where needed. Prefer environment or configuration checks to `#if DEBUG`, so that the build you test is the build you ship.

## Transaction and Event Middleware

Example of the `wrap` middleware used by the profiles above. Both check `context.Success`, so that nothing is committed
or published unless the pipeline succeeds.

```csharp
public static class PipelineMiddleware
{
    public static IPipelineBuilder<TStart, TOutput> WithTransaction<TStart, TOutput>( this IPipelineBuilder<TStart, TOutput> builder, IUnitOfWork unitOfWork )
    {
        return builder.WrapAsync( async ( context, argument, next ) =>
        {
            // rolls back on dispose unless committed
            await using var transaction = await unitOfWork.BeginAsync( context.CancellationToken );

            var result = await next( context, argument );

            if ( context.Success )
                await transaction.CommitAsync( context.CancellationToken );

            return result;
        } );
    }

    public static IPipelineBuilder<TStart, TOutput> WithEvents<TStart, TOutput>( this IPipelineBuilder<TStart, TOutput> builder, IEventPublisher events )
    {
        return builder.WrapAsync( async ( context, argument, next ) =>
        {
            var result = await next( context, argument );

            if ( context.Success )
                await events.PublishAsync( result );

            return result;
        } );
    }
}
```

### Errors and Cancellation

| Outcome                             | Transaction                             | Event         |
| ----------------------------------- | --------------------------------------- | ------------- |
| All steps succeed                   | Committed                               | Published     |
| A step throws                       | Rolled back                             | Not published |
| The token is canceled               | Rolled back, or never begun             | Not published |
| A step calls `CancelAfter( value )` | Rolled back, but the value is returned  | Not published |
| The commit throws                   | Rolled back                             | Not published |
| Publishing throws                   | Committed, but the command has an error | Failed        |

:warning: Cancellation, validation failures, and errors in a composed command do not throw through a wrap. Without the
`context.Success` check, a canceled command would still commit.

:warning: The event is lost if publishing fails, or if the command is canceled just after the commit. If that matters,
save the event in the same transaction and publish it separately.

## Composed Commands

A command applies its own profiles even when it is composed into another command. When both are write commands there are
two transactions. If the inner command fails, both roll back. If the outer command fails after the inner command has
finished, the inner transaction stays committed.

:warning: If both must succeed or fail together, the unit of work should join the open transaction instead of beginning
another.
