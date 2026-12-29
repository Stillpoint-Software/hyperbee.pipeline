---
title: Pipeline Profiles
description: "Give each kind of command its own middleware with pipeline profiles and factories, including claims checks."
parent: Middleware
nav_order: 5
---

# Pipeline Profiles

A [middleware provider](middleware/providers.html) applies the same middleware to every pipeline. Most applications have several
kinds of commands, and each kind needs something different. A **profile** defines the middleware for one kind, and a **pipeline
factory** combines the profiles that a command needs.

The library provides the base classes `PipelineProfile` and `ComposedPipelineFactory`. The profiles themselves are yours. The
ones on this page are examples to start from.

## The Problem

Without profiles, every command repeats its middleware, in the right order:

```csharp
public class RateClient( HttpClient http )
{
    public FunctionAsync<string, decimal> CreatePipeline()
    {
        return PipelineFactory
            .Start<string>()
            .WithStepLogging()
            .PipeAsync( GetRateAsync )
            .WithRetry( 3 )
            .WithTiming()
            .Build();
    }

    private async Task<decimal> GetRateAsync( IPipelineContext context, string currency )
    {
        return await http.GetFromJsonAsync<decimal>( $"rates/{currency}", context.CancellationToken );
    }
}

public static class ExampleMiddleware
{
    public static IPipelineStartBuilder<TStart, TOutput> WithStepLogging<TStart, TOutput>(
        this IPipelineStartBuilder<TStart, TOutput> builder )
    {
        return builder.HookAsync( async ( context, argument, next ) =>
        {
            context.Logger?.LogDebug( "Step {Step}", context.Name );
            return await next( context, argument );
        } );
    }

    public static IPipelineBuilder<TStart, TOutput> WithTiming<TStart, TOutput>(
        this IPipelineBuilder<TStart, TOutput> builder )
    {
        return builder.WrapAsync( async ( context, argument, next ) =>
        {
            var started = TimeProvider.System.GetTimestamp();

            try
            {
                return await next( context, argument );
            }
            finally
            {
                context.Logger?.LogInformation(
                    "Completed in {Elapsed}", TimeProvider.System.GetElapsedTime( started ) );
            }
        } );
    }

    public static IPipelineBuilder<TStart, TOutput> WithRetry<TStart, TOutput>(
        this IPipelineBuilder<TStart, TOutput> builder, int maxAttempts )
    {
        return builder.WrapAsync( async ( context, argument, next ) =>
        {
            for ( var attempt = 1; ; attempt++ )
            {
                try
                {
                    return await next( context, argument );
                }
                catch ( HttpRequestException ) when ( attempt < maxAttempts )
                {
                }
            }
        } );
    }
}
```

A new command that forgets one line still compiles and still works, until the day that the line was needed.

## Define Profiles

Extend `PipelineProfile` and override the methods that you need:

| Method | Called | Use it for |
| ------ | ------ | ---------- |
| `OnStart` | Before the steps are added | Hooks |
| `OnBuild` | After the steps are added | Wraps |
| `OnAuthorize` | After `OnBuild` of every profile | [Claims checks](#checking-claims-in-a-profile) |

Here every command needs logging and timing, commands that call another service also need a retry, and commands that write to the
database need a transaction:

```csharp
public class DefaultProfile : PipelineProfile
{
    public override IPipelineStartBuilder<TStart, TStart> OnStart<TStart>( IPipelineStartBuilder<TStart, TStart> builder )
    {
        return builder.WithStepLogging();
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

public interface IUnitOfWork
{
    Task<IAsyncDisposable> BeginAsync( CancellationToken cancellation );
    Task CommitAsync( CancellationToken cancellation );
}

public static class TransactionMiddleware
{
    public static IPipelineBuilder<TStart, TOutput> WithTransaction<TStart, TOutput>(
        this IPipelineBuilder<TStart, TOutput> builder, IUnitOfWork unitOfWork )
    {
        return builder.WrapAsync( async ( context, argument, next ) =>
        {
            await using var transaction = await unitOfWork.BeginAsync( context.CancellationToken );
            var result = await next( context, argument );

            if ( context.Success )
                await unitOfWork.CommitAsync( context.CancellationToken );

            return result;
        } );
    }
}
```

Profiles use the same builder extensions as any pipeline. They come from the container, so they can take dependencies in their
constructor. [Transactions](middleware/transactions.html) and [Retries and Timeouts](middleware/resilience.html) explain the
middleware used here.

## Define Factories

A factory names a kind of command. Define an interface for it, and extend `ComposedPipelineFactory` with the profiles that it
combines:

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

The last profile is the outermost, as with chained calls to `HookAsync` and `WrapAsync`. Here, timing covers the retries and the
transaction.

Register both:

```csharp
services.AddPipelineProfile<DefaultProfile>();
services.AddPipelineProfile<HttpProfile>();
services.AddPipelineProfile<DatabaseProfile>();

services.AddPipelineFactory<IDefaultPipelineFactory, DefaultPipelineFactory>();
services.AddPipelineFactory<IHttpPipelineFactory, HttpPipelineFactory>();
services.AddPipelineFactory<IDatabasePipelineFactory, DatabasePipelineFactory>();
```

They are transient by default. Pass a `ServiceLifetime` to change that. `DatabaseProfile` depends on a unit of work, which is
usually scoped, so a singleton command must not inject `IDatabasePipelineFactory`.

## Use a Factory in a Command

Inject the factory, and call `Create`. The command holds only its own steps:

```csharp
public record Rate( string Currency, decimal Value );

public interface IFetchRateCommand : ICommandFunction<string, Rate>;

public class FetchRateCommand(
    HttpClient http,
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

    private async Task<Rate> GetRateAsync( IPipelineContext context, string currency )
    {
        return await http.GetFromJsonAsync<Rate>( $"rates/{currency}", context.CancellationToken );
    }
}
```

For a `CommandProcedure`, call `CreateProcedure`.

## Checking Claims in a Profile

Override `OnAuthorize` to check permissions for every command that uses the profile. `RequireAuth` comes from
[`Hyperbee.Pipeline.Auth`](security.html):

```csharp
using Hyperbee.Pipeline.Auth;

public class AdminProfile : PipelineProfile
{
    public override IPipelineBuilder<TStart, TOutput> OnAuthorize<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder )
    {
        return builder.RequireAuth( ( context, argument, user ) => user.HasClaim( "role", "admin" ) );
    }
}
```

The check runs before the hooks, wraps, and steps of the command, whatever the order of the profiles. If it fails, none of them run.
When more than one profile has a check, every check must pass.

A denied call does not reach the logging and timing of the other profiles either. See
[Audit denied calls](security/hardening.html#audit-denied-calls) to record them.

:::caution
`OnAuthorize` protects a command from its own middleware. It does not protect it from a cache in the command that calls it. See
[Cache after the check](security/hardening.html#cache-after-the-check).
:::

## Composing Commands

Commands that use different factories can be [composed](commands/composing.html) like any others. Each one applies its own
profiles. Here `ImportRateCommand` fetches a rate with one command, and saves it with another:

```csharp
public interface ISaveRateCommand : ICommandFunction<Rate, Rate>;

public interface IImportRateCommand : ICommandFunction<string, Rate>;

public class SaveRateCommand(
    IDatabasePipelineFactory pipelines,
    IPipelineContextFactory pipelineContextFactory,
    ILogger<SaveRateCommand> logger
) : CommandFunction<Rate, Rate>( pipelineContextFactory, logger ), ISaveRateCommand
{
    protected override FunctionAsync<Rate, Rate> CreatePipeline()
    {
        return pipelines.Create<Rate, Rate>( builder =>
            builder
                .CallAsync( InsertRateAsync )
        );
    }

    private static Task InsertRateAsync( IPipelineContext context, Rate rate )
    {
        return Task.CompletedTask; // write to the database
    }
}

public class ImportRateCommand(
    IFetchRateCommand fetchRate,
    ISaveRateCommand saveRate,
    IDefaultPipelineFactory pipelines,
    IPipelineContextFactory pipelineContextFactory,
    ILogger<ImportRateCommand> logger
) : CommandFunction<string, Rate>( pipelineContextFactory, logger ), IImportRateCommand
{
    protected override FunctionAsync<string, Rate> CreatePipeline()
    {
        return pipelines.Create<string, Rate>( builder =>
            builder
                .PipeAsync( fetchRate )
                .PipeAsync( saveRate )
        );
    }
}
```

When the first request fails and the retry succeeds, this happens:

```text
import: begin timing
  fetch: begin timing
    GetRateAsync (fails)
    GetRateAsync (succeeds)
  fetch: end timing
  save: begin timing
    begin transaction
    InsertRateAsync
    commit
  save: end timing
import: end timing
```

If every attempt fails, the pipeline halts and the transaction never begins.

Choose the factory for the outer command with care:

- **Use the default factory for a command that only composes others.** With the database factory, `ImportRateCommand` would hold a
  transaction open while it waits for the other service, and the inner command would begin a second one.
- **Put the retry in the command that makes the request.** A composed command records its exception and does not throw it, so a retry
  around `ImportRateCommand` would never run.

## Replace a Profile per Environment

Register a derived class in place of a profile. Factories and commands do not change:

```csharp
if ( builder.Environment.IsDevelopment() )
    builder.Services.AddPipelineProfile<HttpProfile, NoRetryProfile>();

public class NoRetryProfile : HttpProfile
{
    public override IPipelineBuilder<TStart, TOutput> OnBuild<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder )
    {
        return builder; // fail fast on a developer's machine
    }
}
```

The last registration of a profile wins, so add this one after the default. Prefer a check of the environment or the configuration
to `#if DEBUG`, so that the build you test is the build you ship.

## Rules to Remember

- Hooks run inside wraps, whatever the order of the profiles.
- The wraps of one profile stay together. The wraps of another profile cannot run between them. Split a profile when you need that.
- Prefer constructor injection to `context.ServiceProvider` in a profile. The context often holds the root container, which must not
  be used to resolve scoped services.
- A profile method that returns `null` throws an `InvalidOperationException` when the pipeline is created.
