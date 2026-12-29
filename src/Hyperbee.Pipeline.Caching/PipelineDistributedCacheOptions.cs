using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Options;

namespace Hyperbee.Pipeline.Caching;

public class PipelineDistributedCacheOptions : DistributedCacheEntryOptions, IOptions<PipelineDistributedCacheOptions>
{
    public string Key { get; set; }
    public PipelineDistributedCacheOptions Value => this;

    // The configured options are one instance shared by every call. Each call gets its own
    // copy, so that setting the key or an expiration never affects another call.
    internal static PipelineDistributedCacheOptions CreateCopy( PipelineDistributedCacheOptions source )
    {
        var copy = new PipelineDistributedCacheOptions();

        if ( source == null )
            return copy;

        copy.Key = source.Key;
        copy.AbsoluteExpiration = source.AbsoluteExpiration;
        copy.AbsoluteExpirationRelativeToNow = source.AbsoluteExpirationRelativeToNow;
        copy.SlidingExpiration = source.SlidingExpiration;

        return copy;
    }
}
