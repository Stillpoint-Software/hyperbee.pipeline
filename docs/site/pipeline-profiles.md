---
layout: default
title: Pipeline Profiles
nav_order: 5
---

# Pipeline Profiles

A [middleware provider](middleware.md#middleware-provider) applies the same middleware to every pipeline that uses it.
When different kinds of commands need different middleware, you can use a `PipelineProfile` to define the middleware for
each kind in one place, and a pipeline factory to combine the profiles that a command needs.

See [Middleware](middleware.md) for an introduction to hooks and wraps.

## Defining a Profile

Extend `PipelineProfile` and override `OnStart` to add hooks, `OnBuild` to add wraps, or both. A profile can add one
piece of middleware or several. Profiles use the same builder extensions as any other pipeline, and can take
dependencies from DI.

In this example every command needs logging and timing, commands that call a third party also need to retry, and commands
that write to the database also need a transaction:

```csharp
public class DefaultProfile : PipelineProfile
{
    public override IPipelineStartBuilder<TStart, TStart> OnStart<TStart>( IPipelineStartBuilder<TStart, TStart> builder )
    {
        return builder.WithLogging();
    }

    public override IPipelineBuilder<TStart, TOutput> OnBuild<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder )
    {
        return builder.WithTiming();
    }
}

public class HttpProfile : PipelineProfile
{
    public override IPipelineBuilder<TStart, TOutput> OnBuild<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder )
    {
        return builder.WithRetry( 3 );
    }
}

public class DatabaseProfile( IUnitOfWork unitOfWork ) : PipelineProfile
{
    public override IPipelineBuilder<TStart, TOutput> OnBuild<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder )
    {
        return builder.WithTransaction( unitOfWork );
    }
}
```

`WithLogging` is defined in [Middleware](middleware.md#hook), `WithRetry` in
[Advanced Patterns](advanced-patterns.md#custom-retry-wrap), and the others [below](#timing-and-transaction-middleware).

## Defining a Pipeline Factory

Extend `ComposedPipelineFactory` and pass it the profiles to apply. The first profile is the outermost:

```csharp
public interface IDefaultPipelineFactory : IPipelineFactory;
public interface IHttpPipelineFactory : IPipelineFactory;
public interface IDatabasePipelineFactory : IPipelineFactory;

public class DefaultPipelineFactory( DefaultProfile common )
    : ComposedPipelineFactory( common ), IDefaultPipelineFactory;

public class HttpPipelineFactory( DefaultProfile common, HttpProfile http )
    : ComposedPipelineFactory( common, http ), IHttpPipelineFactory;

public class DatabasePipelineFactory( DefaultProfile common, DatabaseProfile database )
    : ComposedPipelineFactory( common, database ), IDatabasePipelineFactory;
```

Register the profiles and the factories with DI:

```csharp
services.AddScoped<DefaultProfile>();
services.AddScoped<HttpProfile>();
services.AddScoped<DatabaseProfile>();

services.AddScoped<IDefaultPipelineFactory, DefaultPipelineFactory>();
services.AddScoped<IHttpPipelineFactory, HttpPipelineFactory>();
services.AddScoped<IDatabasePipelineFactory, DatabasePipelineFactory>();
```

Prefer constructor injection for the dependencies of a profile. With `includeAllServices: true`, `context.ServiceProvider`
is the root container, so it should not be used to resolve scoped services.

## Using a Pipeline Factory

Inject the factory into a command and use its `Create` method. It applies the hooks from each profile after `Start`
and the wraps before `Build` automatically:

```csharp
public class FetchRateCommand(
    IHttpPipelineFactory pipelines,
    IPipelineContextFactory pipelineContextFactory,
    ILogger<FetchRateCommand> logger
) : CommandFunction<string, Rate>( pipelineContextFactory, logger ), IFetchRateCommand
{
    protected override FunctionAsync<string, Rate> CreatePipeline()
    {
        return pipelines.Create<string, Rate>( builder =>
            builder
                .PipeAsync( GetRateAsync )
        );
    }

    // ... step methods
}
```

This is equivalent to adding the middleware manually:

```csharp
return PipelineFactory
    .Start<string>()
    .WithLogging()
    .PipeAsync( GetRateAsync )
    .WithRetry( 3 )
    .WithTiming()
    .Build();
```

For a `CommandProcedure`, use `CreateProcedure` instead of `Create`.

:warning: The first profile passed to a factory is the outermost, but inside `OnBuild` the last call is the outermost, as
in any other pipeline. To move `HttpProfile` into `DefaultProfile`, write `builder.WithRetry( 3 ).WithTiming()`.

:warning: Hooks always run inside wraps, whatever the order of the profiles. The wraps from one profile stay together, so
the wraps from another profile cannot run between them.

## Composing Commands

Commands that use different factories can be composed like any other
[command](command-pattern.md#composing-commands-into-pipelines). Here `SaveRateCommand` uses the database factory, and
`ImportRateCommand` uses the default factory to run both commands:

```csharp
public class SaveRateCommand(
    IDatabasePipelineFactory pipelines,
    IPipelineContextFactory pipelineContextFactory,
    ILogger<SaveRateCommand> logger
) : CommandFunction<Rate, SavedRate>( pipelineContextFactory, logger ), ISaveRateCommand
{
    protected override FunctionAsync<Rate, SavedRate> CreatePipeline()
    {
        return pipelines.Create<Rate, SavedRate>( builder =>
            builder
                .PipeAsync( InsertRateAsync )
        );
    }

    // ... step methods
}

public class ImportRateCommand(
    IFetchRateCommand fetchRate,
    ISaveRateCommand saveRate,
    IDefaultPipelineFactory pipelines,
    IPipelineContextFactory pipelineContextFactory,
    ILogger<ImportRateCommand> logger
) : CommandFunction<string, SavedRate>( pipelineContextFactory, logger ), IImportRateCommand
{
    protected override FunctionAsync<string, SavedRate> CreatePipeline()
    {
        return pipelines.Create<string, SavedRate>( builder =>
            builder
                .PipeAsync( fetchRate )
                .PipeAsync( saveRate )
        );
    }
}
```

_order of execution, when the first request fails (logging not shown):_

```
import: begin timing
  fetch: begin timing
    GetRateAsync (fails)
    GetRateAsync (retry)
  fetch: end timing
  save: begin timing
    begin transaction
    InsertRateAsync
    commit transaction
  save: end timing
import: end timing
```

If every attempt to fetch fails, or the command is canceled, the pipeline halts and the transaction never begins. If the
insert fails, the transaction rolls back.

Each command applies its own profiles, so the middleware in `DefaultProfile` runs once for each of the three commands.

:warning: Use the default factory for a command that composes other commands. With the database factory,
`ImportRateCommand` would hold a transaction open while it waits for the third party, and `SaveRateCommand` would begin a
second transaction. If the outer command then failed, the inner transaction would stay committed.

:warning: `WithRetry` must be applied to the command that makes the request. A composed command records its exception on the
context instead of throwing it, so a retry around `ImportRateCommand` would never run.

## Replacing a Profile per Environment

Replace a profile by registering a derived class. Commands and factories do not change:

```csharp
if ( builder.Environment.IsDevelopment() )
    services.AddScoped<HttpProfile, LocalHttpProfile>();
```

To add behavior in only some environments, include a profile that does nothing by default in the factory, and replace it
where needed. Prefer environment or configuration checks to `#if DEBUG`, so that the build you test is the build you ship.

## Timing and Transaction Middleware

Example of the `wrap` middleware used by the profiles above.

```csharp
public static class PipelineMiddleware
{
    public static IPipelineBuilder<TStart, TOutput> WithTiming<TStart, TOutput>( this IPipelineBuilder<TStart, TOutput> builder )
    {
        return builder.WrapAsync( async ( context, argument, next ) =>
        {
            var stopwatch = Stopwatch.StartNew();

            try
            {
                return await next( context, argument );
            }
            finally
            {
                context.Logger?.LogInformation( "Completed in {Elapsed}", stopwatch.Elapsed );
            }
        } );
    }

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
}
```

:warning: Always check `context.Success` before committing. Cancellation, validation failures, and errors in a composed
command do not throw through a wrap, so without the check a canceled command would still commit.
