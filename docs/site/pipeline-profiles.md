---
layout: default
title: Pipeline Profiles
description: "Give each kind of command its own middleware with pipeline profiles and factories, including claims checks."
nav_order: 5
---

# Pipeline Profiles

A [middleware provider](middleware.html#middleware-provider) applies the same middleware to every pipeline that uses it.
When different kinds of commands need different middleware, you can use a `PipelineProfile` to define the middleware for
each kind in one place, and a pipeline factory to combine the profiles that a command needs.

The library provides `PipelineProfile` and `ComposedPipelineFactory`, but no profiles of its own. The profiles, factories
and middleware on this page are examples to use as a starting point for yours.

See [Middleware](middleware.html) for an introduction to hooks and wraps.

## Defining a Profile

Extend `PipelineProfile` and override `OnStart` to add hooks, `OnBuild` to add wraps, or both. To check claims, override
[`OnAuthorize`](#checking-claims-in-a-profile). A profile can add one piece of middleware or several. Profiles use the same builder extensions as any other pipeline, and can take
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

`WithLogging` is defined in [Middleware](middleware.html#hook), `WithRetry` in
[Advanced Patterns](advanced-patterns.html#custom-retry-wrap), and the others [below](#timing-and-transaction-middleware).

## Defining a Pipeline Factory

Extend `ComposedPipelineFactory` and pass it the profiles to apply. The last profile is the outermost, in the same way as
chained `Hook` and `Wrap` calls:

```csharp
public interface IDefaultPipelineFactory : IComposedPipelineFactory;
public interface IHttpPipelineFactory : IComposedPipelineFactory;
public interface IDatabasePipelineFactory : IComposedPipelineFactory;

public class DefaultPipelineFactory( DefaultProfile common )
    : ComposedPipelineFactory( common ), IDefaultPipelineFactory;

public class HttpPipelineFactory( HttpProfile http, DefaultProfile common )
    : ComposedPipelineFactory( http, common ), IHttpPipelineFactory;

public class DatabasePipelineFactory( DatabaseProfile database, DefaultProfile common )
    : ComposedPipelineFactory( database, common ), IDatabasePipelineFactory;
```

Register the profiles and the factories with DI:

```csharp
services.AddPipelineProfile<DefaultProfile>();
services.AddPipelineProfile<HttpProfile>();
services.AddPipelineProfile<DatabaseProfile>();

services.AddPipelineFactory<IDefaultPipelineFactory, DefaultPipelineFactory>();
services.AddPipelineFactory<IHttpPipelineFactory, HttpPipelineFactory>();
services.AddPipelineFactory<IDatabasePipelineFactory, DatabasePipelineFactory>();
```

Profiles and factories are transient by default, like commands. Pass a `ServiceLifetime` to change this. A profile that
does not depend on a scoped service, such as `HttpProfile`, can be a singleton.

**Warning:** `DatabaseProfile` depends on a scoped `IUnitOfWork`, so a singleton command should not
inject `IDatabasePipelineFactory`.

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

**Warning:** Hooks always run inside wraps, whatever the order of the profiles. The wraps from one profile stay together, so
the wraps from another profile cannot run between them.

## Composing Commands

Commands that use different factories can be composed like any other
[command](command-pattern.html#composing-commands-into-pipelines). Here `SaveRateCommand` uses the database factory, and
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

**Warning:** An error only halts the pipeline when `HaltOnError` is `true`, which is the default. When it is `false`,
`SaveRateCommand` still runs after a failed fetch, with a `null` rate. Its transaction begins, and then rolls back because
the context has an error. See [Halt-on-Error](command-pattern.html#halt-on-error-and-the-boundary-model).

Each command applies its own profiles, so the middleware in `DefaultProfile` runs once for each of the three commands.

**Warning:** Use the default factory for a command that composes other commands. With the database factory,
`ImportRateCommand` would hold a transaction open while it waits for the third party, and `SaveRateCommand` would begin a
second transaction. If the outer command then failed, the inner transaction would stay committed.

**Warning:** `WithRetry` must be applied to the command that makes the request. A composed command records its exception on the
context instead of throwing it, so a retry around `ImportRateCommand` would never run.

## Checking Claims in a Profile

Use `RequireAuth` from `Hyperbee.Pipeline.Auth` in `OnAuthorize` to check claims for every command that uses a profile:

```csharp
public class ReaderProfile : PipelineProfile
{
    public override IPipelineBuilder<TStart, TOutput> OnAuthorize<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder )
    {
        return builder.RequireAuth( ( context, argument, claimsPrincipal ) => claimsPrincipal.HasClaim( "Role", "reader" ) );
    }
}
```

The check runs before the hooks, wraps and steps of the command, whatever the order of the profiles. If it returns `false`
the pipeline is canceled and none of them run, so a denied call is not logged or timed by the other profiles. When more
than one profile checks claims, every check must pass.

For a denied call, `ToResult()` returns a 401 response if the user is not authenticated, or a 403 response if they are.

**Warning:** Without a profile, wraps run in the order they are chained. Call `RequireAuth` after all other wraps.

**Warning:** `WithAuth` can be used in `OnStart`, but its check is a step, so every wrap begins before it. A wrap that returns
without calling `next`, such as one that returns a cached result, skips the check. Use `RequireAuth` when a pipeline has
wraps like this.

### Caching Commands that Check Claims

**Warning:** A cache skips everything inside it when it returns a cached result, including claims checks. `OnAuthorize` only
protects a command from its own wraps, not from a cache in the command that calls it:

```csharp
// not safe: after one allowed call, every caller gets the cached result
builder.PipeCacheAsync( cached => cached.PipeAsync( securedCommand ) )
```

Check the claims in the command that does the caching, so that the check runs before the cache. If the result
depends on the user, also include the user in the cache key. By default the key is only the input.

## Replacing a Profile per Environment

Replace a profile by registering a derived class. Commands and factories do not change:

```csharp
if ( builder.Environment.IsDevelopment() )
    services.AddPipelineProfile<HttpProfile, LocalHttpProfile>();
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

**Warning:** Always check `context.Success` before committing. Cancellation, validation failures, and errors in a composed
command do not throw through a wrap, so without the check a canceled command would still commit.

**Warning:** Each `WaitAll` branch has its own context. If a composed command fails in a branch, or a branch is canceled,
`context.Success` is still `true` for the transaction, and it commits. Pass the failure on in the reducer:

```csharp
.WaitAll( builders => builders.Create(
        builder => builder.PipeAsync( saveRate ),
        builder => builder.PipeAsync( saveHistory )
    ),
    reducer: ( ctx, arg, results ) =>
    {
        foreach ( var result in results )
        {
            result.Context.ThrowIfError();

            // keep the cancellation value, such as a 401 or 403 result; it can only be set once
            if ( result.Context.IsCanceled && !ctx.HasCancellationValue )
                ctx.CancelAfter( result.Context.CancellationValue );
        }

        return arg;
    }
)
```
