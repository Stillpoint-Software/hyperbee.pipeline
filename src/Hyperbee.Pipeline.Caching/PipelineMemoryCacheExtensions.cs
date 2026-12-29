using Hyperbee.Pipeline.Extensions.Implementation;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Hyperbee.Pipeline.Caching;

public static class PipelineMemoryCacheExtensions
{
    public static IPipelineBuilder<TStart, TNext> PipeCache<TStart, TOutput, TNext>(
        this IPipelineBuilder<TStart, TOutput> builder,
        Func<IPipelineStartBuilder<TOutput, TOutput>, IPipelineBuilder<TOutput, TNext>> nestedBuilder,
        Func<TOutput, PipelineMemoryCacheOptions, PipelineMemoryCacheOptions> optionsFunc = null )
    {
        ArgumentNullException.ThrowIfNull( nestedBuilder );

        var block = PipelineFactory.Start<TOutput>();
        var function = nestedBuilder( block ).GetPipelineFunction();

        return builder.PipeCacheAsync( function.Function, optionsFunc );
    }

    public static IPipelineBuilder<TStart, TNext> PipeCacheAsync<TStart, TOutput, TNext>(
        this IPipelineBuilder<TStart, TOutput> builder,
        Func<IPipelineStartBuilder<TOutput, TOutput>, IPipelineBuilder<TOutput, TNext>> nestedBuilder,
        Func<TOutput, PipelineMemoryCacheOptions, PipelineMemoryCacheOptions> optionsFunc = null )
    {
        ArgumentNullException.ThrowIfNull( nestedBuilder );

        var block = PipelineFactory.Start<TOutput>();
        var function = nestedBuilder( block ).GetPipelineFunction();

        return builder.PipeCacheAsync( function.Function, optionsFunc );
    }

    public static IPipelineBuilder<TStart, TNext> PipeCache<TStart, TOutput, TNext>(
        this IPipelineBuilder<TStart, TOutput> builder,
        Function<TOutput, TNext> next,
        Func<TOutput, PipelineMemoryCacheOptions, PipelineMemoryCacheOptions> optionsFunc = null )
    {

        // default to using input as key
        optionsFunc ??= ( output, options ) =>
        {
            options.Key = output;
            return options;
        };


        return builder.Pipe( ( context, argument ) =>
        {
            var cache = context
                .ServiceProvider
                .GetService<IMemoryCache>();

            if ( cache == null )
            {
                context.Logger?.LogWarning( "Cache not configured." );
                return next( context, argument );
            }

            var defaultCacheOption = context
                .ServiceProvider
                .GetService<IOptions<PipelineMemoryCacheOptions>>();

            var cacheOption = optionsFunc( argument, PipelineMemoryCacheOptions.CreateCopy( defaultCacheOption?.Value ) );

            if ( cacheOption?.Key != null )
            {
                if ( cache.TryGetValue( cacheOption.Key, out var item ) )
                    return (TNext) item;

                context.Logger?.LogDebug( "Creating cache entry for {Key} not configured", cacheOption.Key );

                using var entry = cache.CreateEntry( cacheOption.Key );
                entry.SetOptions( cacheOption );

                var result = next( context, argument );

                // a canceled or failed pipeline has no result to share; an entry that is
                // disposed without a value is never added to the cache
                if ( !context.IsCanceled && !context.IsError )
                    entry.Value = result;

                return result;
            }

            context.Logger?.LogError( "Cache entries must have a valid key." );
            context.Exception = new InvalidOperationException( "Cache entries must have a valid key." );
            context.CancelAfter();
            return default;

        }, nameof( PipeCache ) );
    }

    public static IPipelineBuilder<TStart, TNext> PipeCacheAsync<TStart, TOutput, TNext>(
        this IPipelineBuilder<TStart, TOutput> builder,
        FunctionAsync<TOutput, TNext> next,
        Func<TOutput, PipelineMemoryCacheOptions, PipelineMemoryCacheOptions> optionsFunc = null )
    {

        // default to using input as key
        optionsFunc ??= ( output, options ) =>
        {
            options.Key = output;
            return options;
        };


        return builder.PipeAsync( async ( context, argument ) =>
        {
            var cache = context
                .ServiceProvider
                .GetService<IMemoryCache>();

            if ( cache == null )
            {
                context.Logger?.LogWarning( "Cache not configured." );
                return await next( context, argument );
            }

            var defaultCacheOption = context
                .ServiceProvider
                .GetService<IOptions<PipelineMemoryCacheOptions>>();

            var cacheOption = optionsFunc( argument, PipelineMemoryCacheOptions.CreateCopy( defaultCacheOption?.Value ) );

            if ( cacheOption?.Key != null )
            {
                if ( cache.TryGetValue( cacheOption.Key, out var item ) )
                    return (TNext) item;

                context.Logger?.LogDebug( "Creating cache entry for {Key} not configured", cacheOption.Key );

                using var entry = cache.CreateEntry( cacheOption.Key );
                entry.SetOptions( cacheOption );

                var result = await next( context, argument );

                // a canceled or failed pipeline has no result to share; an entry that is
                // disposed without a value is never added to the cache
                if ( !context.IsCanceled && !context.IsError )
                    entry.Value = result;

                return result;
            }

            context.Logger?.LogError( "Cache entries must have a valid key." );
            context.Exception = new InvalidOperationException( "Cache entries must have a valid key." );
            context.CancelAfter();
            return default;

        }, nameof( PipeCacheAsync ) );
    }
}
