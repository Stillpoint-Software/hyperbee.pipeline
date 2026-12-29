---
title: Caching
description: "Cache the result of pipeline steps in memory or in a distributed cache, with safe keys and expiration."
nav_order: 10
---

# Caching

`Hyperbee.Pipeline.Caching` adds steps that remember their result. When the cache has a value for the key, the steps inside are
skipped.

```bash
dotnet add package Hyperbee.Pipeline.Caching
```

## Quick Start

```csharp
using Hyperbee.Pipeline.Caching;

var provider = services.AddMemoryCache().BuildServiceProvider();
var contextFactory = PipelineContextFactory.CreateFactory( provider, resetFactory: true );

var getRate = PipelineFactory
    .Start<string>()
    .PipeCacheAsync(
        rates => rates
            .Call( ( ctx, currency ) => Console.WriteLine( $"Loading {currency}" ) )
            .PipeAsync( async ( ctx, currency ) => await Task.FromResult( 1.08m ) ),
        ( currency, _ ) => new PipelineMemoryCacheOptions
        {
            Key = $"rate/{currency}",
            AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes( 10 )
        }
    )
    .Build();

await getRate( contextFactory.Create( logger ), "EUR" );
await getRate( contextFactory.Create( logger ), "EUR" );
await getRate( contextFactory.Create( logger ), "USD" );
```

```text title="Output"
Loading EUR
Loading USD
```

The second call for `EUR` finds the value in the cache.

## Choose a Cache

| | [Memory](caching/memory.html) | [Distributed](caching/distributed.html) |
| --- | --- | --- |
| **Methods** | `PipeCache`, `PipeCacheAsync` | `PipeDistributedCacheAsync` |
| **Stores in** | The memory of the process | Redis, SQL Server, or another `IDistributedCache` |
| **Shared between servers** | No | Yes |
| **Values are** | Kept as objects | Serialized, as JSON by default |

## Always Set the Key

By default the key is the input of the step. That is rarely what you want:

- **Keys are shared.** All pipelines that use the same cache share its keys. Two pipelines that take the same order number would read
  each other's values. Start each key with a name of its own, such as `rate/`.
- **A class makes a poor key.** In the memory cache, two equal objects of a class are different keys. In a distributed cache, the default
  key is the text from `ToString()`, which is only the name of the type for most classes, so every input gets the same entry.

Include everything that the result depends on. If it depends on the user, that includes the user.

## Return New Options

The second argument of the options function holds the configured defaults. The examples here ignore it and return a new object.

:::caution
In version 3.3.0 and earlier, that second argument is shared by all calls. Setting `Key` on it can mix up concurrent calls, so that one
caller receives the value of another. The default key has the same problem. Return a new options object, as shown on these pages, to
avoid it in every version.
:::

A new object does not contain your configured defaults, so set the expiration on it.

## What Is Not Cached

- A result from steps that failed or canceled the pipeline. The next call runs them again.
- Anything, when the cache is not registered. The steps run each time, and a warning is logged.

A key of `null` is an error, and stops the pipeline.

## Check Claims First

A value from the cache skips the steps inside, including claims checks. Put the check around the cache. See
[Cache after the check](security/hardening.html#cache-after-the-check).

## Good to Know

- When two calls miss the same key at the same time, both run the steps. The cache does not make one wait for the other.
- The cached steps count as one step. [Hooks](middleware/hooks.html) of the outer pipeline surround them as a whole, and do not reach
  the steps inside.
