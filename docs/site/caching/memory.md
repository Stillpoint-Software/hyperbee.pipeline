---
title: Memory Cache
description: "Cache steps in process memory with PipeCache and PipeCacheAsync, and set expiration, priority, and defaults."
parent: Caching
nav_order: 1
---

# Memory Cache

The memory cache steps use the `IMemoryCache` from `context.ServiceProvider`.

## Register the Cache

```csharp
services.AddMemoryCache();
services.AddPipeline( includeAllServices: true );
```

To give pipelines a cache of their own, apart from the rest of the application, add it to the services of the context:

```csharp
services.AddPipeline( ( factoryServices, rootProvider ) =>
{
    factoryServices.AddMemoryCache( options => options.SizeLimit = 10_000 );
} );
```

With a `SizeLimit`, every entry needs a `Size` in its options.

## Cache One Step

Pass a function in place of a builder:

```csharp
using Hyperbee.Pipeline.Caching;

public class CustomerLookup( HttpClient http )
{
    public FunctionAsync<string, Customer> Create()
    {
        return PipelineFactory
            .Start<string>()
            .PipeCacheAsync( LoadCustomerAsync, ( id, _ ) => new PipelineMemoryCacheOptions
            {
                Key = $"customer/{id}",
                SlidingExpiration = TimeSpan.FromMinutes( 5 ),
                AbsoluteExpirationRelativeToNow = TimeSpan.FromHours( 1 )
            } )
            .Build();
    }

    private async Task<Customer> LoadCustomerAsync( IPipelineContext context, string id )
    {
        return await http.GetFromJsonAsync<Customer>( $"customers/{id}", context.CancellationToken );
    }
}
```

`PipeCache` does the same for a function that is not async.

## Cache Several Steps

Pass a builder. The input of the first step makes the key, and the result of the last one is cached:

```csharp
using Hyperbee.Pipeline.Caching;

var pipeline = PipelineFactory
    .Start<int>()
    .PipeCacheAsync(
        steps => steps
            .Pipe( ( ctx, year ) => new DateOnly( year, 1, 1 ) )
            .Pipe( ( ctx, day ) => day.DayOfWeek.ToString() ),
        ( year, _ ) => new PipelineMemoryCacheOptions { Key = $"first-weekday/{year}" }
    )
    .Build();
```

## Options

`PipelineMemoryCacheOptions` adds a `Key` to the standard
[`MemoryCacheEntryOptions`](https://learn.microsoft.com/dotnet/api/microsoft.extensions.caching.memory.memorycacheentryoptions):

| Property | Description |
| -------- | ----------- |
| `Key` | The key of the entry. Any object |
| `AbsoluteExpirationRelativeToNow` | Remove the entry after this time |
| `AbsoluteExpiration` | Remove the entry at this moment |
| `SlidingExpiration` | Remove the entry when nobody has read it for this long |
| `Priority` | What to remove first when memory is low |
| `Size` | The size of the entry, when the cache has a limit |

Without an expiration, an entry stays until the process ends or memory runs low.

### Defaults

Configure the options that apply when a step has no options function:

```csharp
using Hyperbee.Pipeline.Caching;

services.AddMemoryCache();
services.Configure<PipelineMemoryCacheOptions>( options =>
{
    options.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes( 10 );
} );
```

The options function receives them as its second argument. Copy what you need to the new object.

`AddPipelineDefaultCacheSettings` is a shortcut for the most common settings: the expiration, the priority and an eviction callback:

```csharp
using Hyperbee.Pipeline;

services.AddMemoryCache();
services.AddPipelineDefaultCacheSettings( absoluteExpirationRelativeToNow: TimeSpan.FromMinutes( 10 ) );
```

:::note
Before version 3.5.0, `AddPipelineDefaultCacheSettings` had no effect. Use `Configure` in those versions.
:::

## Do Not Change Cached Objects

The cache keeps the object itself. If a later step changes it, every reader sees the change. Cache immutable values, such as records.
