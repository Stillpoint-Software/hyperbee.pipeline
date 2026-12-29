---
title: Dependency Injection
description: "Register pipelines, commands, and profiles, choose lifetimes, and control which services a pipeline can use."
nav_order: 7
---

# Dependency Injection

## Quick Setup

Most applications need these lines:

```csharp
builder.Services.AddPipeline( includeAllServices: true );
builder.Services.AddPipelineCommands();
```

| Method | Registers |
| ------ | --------- |
| `AddPipeline` | `IPipelineContextFactory`, which creates the context for each run |
| `AddPipelineCommands` | The [commands](command-pattern.html) in an assembly |
| `AddPipelineProfile`, `AddPipelineFactory` | [Pipeline profiles](pipeline-profiles.html) and factories |
| `AddPipelineValidation` | [Validators](validation.html) |
| `AddClaimPrincipalAccessor` | The [current user](security/current-user.html) |

## Two Ways to Get a Service

**Constructor injection** is the first choice. Commands, profiles, and providers come from the container, so they can ask for what
they need:

```csharp
public class CloseOrderCommand(
    IOrderStore store,
    IPipelineContextFactory pipelineContextFactory,
    ILogger<CloseOrderCommand> logger
) : CommandProcedure<Order>( pipelineContextFactory, logger )
{
    protected override ProcedureAsync<Order> CreatePipeline()
    {
        return PipelineFactory
            .Start<Order>()
            .CallAsync( async ( ctx, order ) => await store.SaveAsync( order, ctx.CancellationToken ) )
            .BuildAsProcedure();
    }
}
```

**`context.ServiceProvider`** is for middleware written as an extension method, which has no constructor. The library's own
extensions use it to find validators, caches, and the current user.

## Choose What the Context Can Resolve

You decide which services `context.ServiceProvider` offers.

### All Services

```csharp
services.AddPipeline( includeAllServices: true );
```

The context gets the application's root container.

### Selected Services

Pass a function to build a separate container. Add services to it, or forward them from the application:

```csharp
services.AddPipeline( ( factoryServices, rootProvider ) =>
{
    factoryServices.AddMemoryCache();
    factoryServices.ProxyService<TimeProvider>( rootProvider );
} );
```

`ProxyService` resolves the service from the root container each time, so a singleton stays the same instance. With this form,
remember to forward what the other packages need:

```csharp
using Hyperbee.Pipeline.Auth;
using Hyperbee.Pipeline.Validation;

services.AddPipeline( ( factoryServices, rootProvider ) =>
{
    factoryServices.ProxyService<IValidatorProvider>( rootProvider );
    factoryServices.ProxyService<IClaimsPrincipalAccessor>( rootProvider );
} );
```

### No Services

```csharp
services.AddPipeline();
```

`context.ServiceProvider` is then `null`. `ValidateAsync`, the caching steps, and claims checks fail without it.

## Register Commands

`AddPipelineCommands` scans an assembly for public, non-abstract classes that implement a command interface. By default it scans the
assembly that calls it:

```csharp
services.AddPipelineCommands();
services.AddPipelineCommandsFromAssemblyContaining<CloseOrderCommand>();
services.AddPipelineCommands( [typeof( CloseOrderCommand ).Assembly, typeof( Order ).Assembly] );
```

Each command is registered under every command interface that it implements. `PlaceOrderCommand : IPlaceOrderCommand` can be injected as
`IPlaceOrderCommand` and as `ICommandFunction<PlaceOrder, Order>`. When two commands share the second one, the container returns the
last one that was registered, so inject your own interface.

The options are the same for each overload:

| Parameter | Default | Description |
| --------- | ------- | ----------- |
| `lifetime` | `Transient` | The lifetime of the commands |
| `filter` | None | Return `false` to skip a command |
| `includeInternalTypes` | `false` | Also register `internal` commands |

```csharp
services.AddPipelineCommands(
    lifetime: ServiceLifetime.Scoped,
    filter: scan => scan.CommandType != typeof( CloseOrderCommand ),
    includeInternalTypes: true
);
```

To register one command by hand, use the container as usual:

```csharp
services.AddTransient<ICommandProcedure<Order>, CloseOrderCommand>();
```

## Lifetimes

| Service | Default | Notes |
| ------- | ------- | ----- |
| Context factory | Singleton | One for the process. See [below](#one-factory-per-process) |
| Commands | Transient | Can be scoped, or singletons if all their dependencies are |
| Profiles and factories | Transient | Must not outlive what they depend on |
| Middleware providers | Your choice | Usually singletons |

The usual rule of the container applies: a service must not depend on one with a shorter lifetime.

### Scoped Services

The context holds the **root** container, not that of the current request. Resolving a scoped service from it, such as a
`DbContext`, fails in the development environment, where ASP.NET Core checks scopes:

```text
InvalidOperationException: Cannot resolve scoped service 'AppDbContext' from root provider.
```

In other environments it does not fail. It returns one instance for the life of the application, which is worse. Inject scoped services
into the constructor of a command or a profile instead. ASP.NET Core creates those in the scope of the request.

The same applies to [validators](validation/fluentvalidation.html#validator-lifetimes).

## Options

Every overload of `AddPipeline` accepts a `configure` function. Its parameter name is required when it is the only argument:

```csharp
services.AddPipeline( configure: options => options.HaltOnError = false );
```

| Option | Default | Description |
| ------ | ------- | ----------- |
| `HaltOnError` | `true` | Stop the outer pipeline when a child pipeline or command fails. See [Continue after an error](syntax/error-handling.html#continue-after-an-error) |

## Without a Container

Create the factory from any `IServiceProvider`:

```csharp
var provider = new ServiceCollection()
    .AddSingleton( TimeProvider.System )
    .BuildServiceProvider();

var factory = PipelineContextFactory.CreateFactory( provider );
var context = factory.Create( logger );
```

After that, `PipelineContextFactory.Instance` returns the same factory.

## One Factory per Process

The context factory is a static instance. The first call to `CreateFactory` creates it, and later calls return the same one,
whatever they pass. This includes the calls that `AddPipeline` makes.

An application with one container never notices. A process that builds several, such as a test run with a `WebApplicationFactory` per
test class, does: every context uses the services of the first container. Pass `resetFactory: true` to replace the instance, and see
[Integration tests](testing.html#integration-tests).
