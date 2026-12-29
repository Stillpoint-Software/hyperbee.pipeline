---
title: Dependency Injection Reference
description: "All the registration methods of the Hyperbee.Pipeline packages, with their options and defaults."
parent: Reference
nav_order: 5
---

# Dependency Injection Reference

Guide: [Dependency Injection](../dependency-injection.html)

## At a Glance

| Method | Package | Registers |
| ------ | ------- | --------- |
| `AddPipeline` | `Hyperbee.Pipeline` | The context factory |
| `AddPipelineCommands` | `Hyperbee.Pipeline` | The commands in an assembly |
| `AddPipelineProfile` | `Hyperbee.Pipeline` | A pipeline profile |
| `AddPipelineFactory` | `Hyperbee.Pipeline` | A composed pipeline factory |
| `AddPipelineValidation` | `Hyperbee.Pipeline.Validation` | Validation, with the provider that you choose |
| `AddClaimPrincipalAccessor` | `Hyperbee.Pipeline.Auth` | Access to the current user |

The methods of `Hyperbee.Pipeline` are in the `Hyperbee.Pipeline` namespace. The others are in the namespace of their package.

## AddPipeline

```cs
public static IServiceCollection AddPipeline(
    this IServiceCollection services,
    bool includeAllServices = false,
    Action<PipelineOptions> configure = null );

public static IServiceCollection AddPipeline(
    this IServiceCollection services,
    Action<IServiceCollection, IServiceProvider> implementationFactory,
    Action<PipelineOptions> configure = null );
```

Registers `IPipelineContextFactory` as a singleton.

| Parameter | Description |
| --------- | ----------- |
| `includeAllServices` | `true` lets the context resolve every service of the application. With `false`, the default, `context.ServiceProvider` is `null` |
| `implementationFactory` | Fills a separate container for the context. Receives the new service collection and the provider of the application |
| `configure` | Sets the [options](#pipelineoptions) |

## PipelineOptions

| Property | Default | Description |
| -------- | ------- | ----------- |
| `HaltOnError` | `true` | Skip the remaining steps after an error |

## ProxyService

```cs
public static IServiceCollection ProxyService<TService>(
    this IServiceCollection services,
    IServiceProvider rootProvider )
    where TService : class;
```

Makes a service of the application available in the separate container of the context. See
[Selected services](../dependency-injection.html#selected-services).

## AddPipelineCommands

```cs
public static IServiceCollection AddPipelineCommands(
    this IServiceCollection services,
    Assembly? assembly = null,
    ServiceLifetime lifetime = ServiceLifetime.Transient,
    Func<CommandScanner.CommandScanResult, bool>? filter = null,
    bool includeInternalTypes = false );

public static IServiceCollection AddPipelineCommands(
    this IServiceCollection services,
    IEnumerable<Assembly> assemblies,
    ServiceLifetime lifetime = ServiceLifetime.Transient,
    Func<CommandScanner.CommandScanResult, bool>? filter = null,
    bool includeInternalTypes = false );

public static IServiceCollection AddPipelineCommandsFromAssemblyContaining<T>(
    this IServiceCollection services,
    ServiceLifetime lifetime = ServiceLifetime.Transient,
    Func<CommandScanner.CommandScanResult, bool>? filter = null,
    bool includeInternalTypes = false );

public static IServiceCollection AddPipelineCommandsFromAssemblyContaining(
    this IServiceCollection services,
    Type type,
    ServiceLifetime lifetime = ServiceLifetime.Transient,
    Func<CommandScanner.CommandScanResult, bool>? filter = null,
    bool includeInternalTypes = false );
```

Registers each command under the interface that it implements. If a command has an interface of its own, such as `IPlaceOrderCommand`, that
is registered too. See [Register commands](../dependency-injection.html#register-commands).

| Parameter | Default | Description |
| --------- | ------- | ----------- |
| `assembly` | The calling assembly | Where to look |
| `lifetime` | `Transient` | The lifetime of the commands |
| `filter` | None | Return `false` to leave a command out |
| `includeInternalTypes` | `false` | Also register commands that are not public |

## Profiles and Factories

```cs
public static IServiceCollection AddPipelineProfile<TProfile>(
    this IServiceCollection services,
    ServiceLifetime lifetime = ServiceLifetime.Transient )
    where TProfile : PipelineProfile;

public static IServiceCollection AddPipelineProfile<TProfile, TImplementation>(
    this IServiceCollection services,
    ServiceLifetime lifetime = ServiceLifetime.Transient )
    where TProfile : PipelineProfile
    where TImplementation : TProfile;

public static IServiceCollection AddPipelineFactory<TFactory, TImplementation>(
    this IServiceCollection services,
    ServiceLifetime lifetime = ServiceLifetime.Transient )
    where TFactory : class, IComposedPipelineFactory
    where TImplementation : class, TFactory;
```

The overload with two type arguments registers another implementation for a profile. See
[Replace a profile per environment](../pipeline-profiles.html#replace-a-profile-per-environment).

## Validation

```cs
public static IServiceCollection AddPipelineValidation(
    this IServiceCollection services,
    Action<IPipelineValidationConfiguration>? configure = null );
```

**Package:** `Hyperbee.Pipeline.Validation.FluentValidation`

```cs
public static IPipelineValidationConfiguration UseFluentValidation(
    this IPipelineValidationConfiguration config,
    Action<FluentValidationOptions>? configure = null );

public FluentValidationOptions ScanAssembly(
    Assembly assembly,
    ServiceLifetime lifetime = ServiceLifetime.Scoped,
    bool includeInternalTypes = false );
```

`UseFluentValidation` registers the provider. `ScanAssembly` registers the validators in an assembly. See
[FluentValidation](../validation/fluentvalidation.html).

## Current User

```cs
public static IServiceCollection AddClaimPrincipalAccessor<T>(
    this IServiceCollection services,
    T claimsPrincipalAccessor )
    where T : IClaimsPrincipalAccessor;

public static IServiceCollection AddClaimPrincipalAccessor( this IServiceCollection services );
```

Without an argument, the user comes from the current HTTP request. See [The Current User](../security/current-user.html).

## Caching

Register the cache with the methods of .NET, such as `AddMemoryCache` or `AddStackExchangeRedisCache`. See [Caching](../caching.html).
