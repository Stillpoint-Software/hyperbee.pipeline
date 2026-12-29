---
title: Distributed Cache
description: "Share cached step results between servers with PipeDistributedCacheAsync, Redis or SQL Server, and a custom serializer."
parent: Caching
nav_order: 2
---

# Distributed Cache

`PipeDistributedCacheAsync` stores results in an `IDistributedCache`, so that all your servers share them.

## Register the Cache

Use any implementation of `IDistributedCache`. For Redis:

```bash
dotnet add package Microsoft.Extensions.Caching.StackExchangeRedis
```

```csharp
builder.Services.AddStackExchangeRedisCache( options =>
{
    options.Configuration = builder.Configuration.GetConnectionString( "Redis" );
    options.InstanceName = "orders/";
} );

builder.Services.AddPipeline( includeAllServices: true );
```

For development and tests, `AddDistributedMemoryCache` keeps the values in memory.

## Cache a Step

```csharp
using Hyperbee.Pipeline.Caching;

var provider = services.AddDistributedMemoryCache().BuildServiceProvider();
var contextFactory = PipelineContextFactory.CreateFactory( provider, resetFactory: true );

var getCustomer = PipelineFactory
    .Start<string>()
    .PipeDistributedCacheAsync(
        async ( ctx, id ) =>
        {
            Console.WriteLine( $"Loading {id}" );
            return await Task.FromResult( new Customer( id, "Ada" ) );
        },
        ( id, _ ) => new PipelineDistributedCacheOptions
        {
            Key = $"customer/{id}",
            AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes( 30 )
        }
    )
    .Build();

await getCustomer( contextFactory.Create( logger ), "c-1" );
var customer = await getCustomer( contextFactory.Create( logger ), "c-1" );

Console.WriteLine( customer.Name );
```

```text title="Output"
Loading c-1
Ada
```

To cache several steps, pass a builder in place of the function, as with the [memory cache](memory.html#cache-several-steps).

`PipelineDistributedCacheOptions` adds a `Key` to `DistributedCacheEntryOptions`. The key is a `string`. Always set it. The default is the
text of the input, which is the same for every object of most classes.

## Serialization

Values are stored as JSON, with `System.Text.Json` and its default options. The type must survive a round trip, so it needs public
properties and a constructor that the serializer can use.

To change the format, implement `ICacheSerializer`:

```csharp
using System.Text.Json;
using Hyperbee.Pipeline.Caching;

public class WebJsonCacheSerializer : ICacheSerializer
{
    private static readonly JsonSerializerOptions Options = new( JsonSerializerDefaults.Web );

    public Task<byte[]> SerializeAsync<T>( T item, CancellationToken cancellationToken = default )
    {
        return Task.FromResult( JsonSerializer.SerializeToUtf8Bytes( item, Options ) );
    }

    public Task<T> DeserializeAsync<T>( byte[] bytes, CancellationToken cancellationToken = default )
    {
        return Task.FromResult( JsonSerializer.Deserialize<T>( bytes, Options ) );
    }
}
```

```csharp
using Hyperbee.Pipeline.Caching;

services.AddSingleton<ICacheSerializer, WebJsonCacheSerializer>();
```

Entries outlive a deployment. When the shape of a cached type changes, put a version in the key, such as `customer/v2/{id}`.

## When the Cache Is Down

An exception from the cache, such as a lost connection, fails the step like any other exception. To carry on without the cache, wrap
your `IDistributedCache` in one that catches those exceptions and reports a miss.
