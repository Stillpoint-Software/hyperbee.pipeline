using Hyperbee.Pipeline.Caching;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;

// ReSharper disable CheckNamespace
namespace Hyperbee.Pipeline;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Sets the default options for the memory cache steps. An options callback on a step can override them for each call.
    /// </summary>
    /// <param name="services">The service collection that the pipelines use.</param>
    /// <param name="absoluteExpiration">A fixed time at which every entry expires. Entries added after that time are not kept.</param>
    /// <param name="absoluteExpirationRelativeToNow">How long each entry is kept after it is added.</param>
    /// <param name="priority">The priority for keeping entries when the cache is compacted.</param>
    /// <param name="callbackRegistration">A callback to run when an entry is evicted.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddPipelineDefaultCacheSettings(
        this IServiceCollection services,
        DateTimeOffset? absoluteExpiration = null,
        TimeSpan? absoluteExpirationRelativeToNow = null,
        CacheItemPriority priority = CacheItemPriority.Normal,
        PostEvictionCallbackRegistration callbackRegistration = null
    )
    {
        // the cache steps read IOptions<PipelineMemoryCacheOptions>
        return services.Configure<PipelineMemoryCacheOptions>( options =>
        {
            if ( absoluteExpiration.HasValue )
                options.AbsoluteExpiration = absoluteExpiration;

            if ( absoluteExpirationRelativeToNow.HasValue )
                options.AbsoluteExpirationRelativeToNow = absoluteExpirationRelativeToNow;

            options.Priority = priority;

            // a null callback makes adding a cache entry throw
            if ( callbackRegistration != null )
                options.PostEvictionCallbacks.Add( callbackRegistration );
        } );
    }
}
