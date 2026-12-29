using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Hyperbee.Pipeline.Caching;

public class PipelineMemoryCacheOptions : MemoryCacheEntryOptions, IOptions<PipelineMemoryCacheOptions>
{
    public object Key { get; set; }
    public PipelineMemoryCacheOptions Value => this;

    // The configured options are one instance shared by every call. Each call gets its own
    // copy, so that setting the key or an expiration never affects another call.
    internal static PipelineMemoryCacheOptions CreateCopy( PipelineMemoryCacheOptions source )
    {
        var copy = new PipelineMemoryCacheOptions();

        if ( source == null )
            return copy;

        copy.Key = source.Key;
        copy.AbsoluteExpiration = source.AbsoluteExpiration;
        copy.AbsoluteExpirationRelativeToNow = source.AbsoluteExpirationRelativeToNow;
        copy.SlidingExpiration = source.SlidingExpiration;
        copy.Priority = source.Priority;
        copy.Size = source.Size;

        foreach ( var token in source.ExpirationTokens )
            copy.ExpirationTokens.Add( token );

        foreach ( var callback in source.PostEvictionCallbacks )
            copy.PostEvictionCallbacks.Add( callback );

        return copy;
    }
}
