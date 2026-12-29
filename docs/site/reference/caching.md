---
title: Caching Reference
description: "Signatures and rules for PipeCache, PipeCacheAsync, PipeDistributedCacheAsync, their options, and ICacheSerializer."
parent: Reference
nav_order: 9
---

# Caching Reference

**Package:** `Hyperbee.Pipeline.Caching` · **Namespace:** `Hyperbee.Pipeline.Caching`

Guide: [Caching](../caching.html)

## Memory Cache

```cs
public static IPipelineBuilder<TStart, TNext> PipeCache<TStart, TOutput, TNext>(
    this IPipelineBuilder<TStart, TOutput> builder,
    Func<IPipelineStartBuilder<TOutput, TOutput>, IPipelineBuilder<TOutput, TNext>> nestedBuilder,
    Func<TOutput, PipelineMemoryCacheOptions, PipelineMemoryCacheOptions> optionsFunc = null );

public static IPipelineBuilder<TStart, TNext> PipeCacheAsync<TStart, TOutput, TNext>(
    this IPipelineBuilder<TStart, TOutput> builder,
    Func<IPipelineStartBuilder<TOutput, TOutput>, IPipelineBuilder<TOutput, TNext>> nestedBuilder,
    Func<TOutput, PipelineMemoryCacheOptions, PipelineMemoryCacheOptions> optionsFunc = null );

public static IPipelineBuilder<TStart, TNext> PipeCache<TStart, TOutput, TNext>(
    this IPipelineBuilder<TStart, TOutput> builder,
    Function<TOutput, TNext> next,
    Func<TOutput, PipelineMemoryCacheOptions, PipelineMemoryCacheOptions> optionsFunc = null );

public static IPipelineBuilder<TStart, TNext> PipeCacheAsync<TStart, TOutput, TNext>(
    this IPipelineBuilder<TStart, TOutput> builder,
    FunctionAsync<TOutput, TNext> next,
    Func<TOutput, PipelineMemoryCacheOptions, PipelineMemoryCacheOptions> optionsFunc = null );
```

Uses the `IMemoryCache` of the context.

## Distributed Cache

```cs
public static IPipelineBuilder<TStart, TNext> PipeDistributedCacheAsync<TStart, TOutput, TNext>(
    this IPipelineBuilder<TStart, TOutput> builder,
    Func<IPipelineStartBuilder<TOutput, TOutput>, IPipelineBuilder<TOutput, TNext>> nestedBuilder,
    Func<TOutput, PipelineDistributedCacheOptions, PipelineDistributedCacheOptions> optionsFunc = null );

public static IPipelineBuilder<TStart, TNext> PipeDistributedCacheAsync<TStart, TOutput, TNext>(
    this IPipelineBuilder<TStart, TOutput> builder,
    FunctionAsync<TOutput, TNext> next,
    Func<TOutput, PipelineDistributedCacheOptions, PipelineDistributedCacheOptions> optionsFunc = null );
```

Uses the `IDistributedCache` of the context, and its `ICacheSerializer`, if there is one.

## Rules

| Situation | What happens |
| --------- | ------------ |
| The key is in the cache | The steps are skipped |
| The key is missing | The steps run, and the result is stored |
| The steps fail, or stop the pipeline | Nothing is stored |
| The result is `null` | It is stored |
| The cache is not registered | The steps run, and a warning is logged |
| The key is `null` | The pipeline stops with an error |

## Options

| Type | Extends | `Key` | Default key |
| ---- | ------- | ----- | ----------- |
| `PipelineMemoryCacheOptions` | `MemoryCacheEntryOptions` | `object` | The input |
| `PipelineDistributedCacheOptions` | `DistributedCacheEntryOptions` | `string` | The input, as text |

`optionsFunc` receives the input and the configured defaults, and returns the options to use. Always set `Key`, on a **new** options object.
See [Always set the key](../caching.html#always-set-the-key).

### Default Settings

```cs
public static IServiceCollection AddPipelineDefaultCacheSettings(
    this IServiceCollection services,
    DateTimeOffset? absoluteExpiration = null,
    TimeSpan? absoluteExpirationRelativeToNow = null,
    CacheItemPriority priority = CacheItemPriority.Normal,
    PostEvictionCallbackRegistration callbackRegistration = null );
```

**Namespace:** `Hyperbee.Pipeline`. Sets the defaults for the memory cache. See [Defaults](../caching/memory.html#defaults).

## ICacheSerializer

```cs
public interface ICacheSerializer
{
    public Task<byte[]> SerializeAsync<T>( T item, CancellationToken cancellationToken = default );
    public Task<T> DeserializeAsync<T>( byte[] bytes, CancellationToken cancellationToken = default );
}
```

`JsonCacheSerializer` is the default. It uses `System.Text.Json`. See [Serialization](../caching/distributed.html#serialization).
