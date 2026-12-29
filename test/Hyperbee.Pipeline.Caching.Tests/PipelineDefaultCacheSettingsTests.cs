using Hyperbee.Pipeline.Context;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Internal;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Hyperbee.Pipeline.Caching.Tests;

[TestClass]
public class PipelineDefaultCacheSettingsTests
{
    [TestMethod]
    public async Task Should_ExpireEntry_WhenDefaultExpirationIsSet()
    {
        // Arrange
        var clock = new TestSystemClock { UtcNow = DateTimeOffset.UtcNow };
        var calls = 0;

        var command = PipelineFactory
            .Start<string>()
            .PipeCache( ( ctx, arg ) => ++calls )
            .Build();

        using var provider = CreateProvider( clock, services => services
            .AddPipelineDefaultCacheSettings( absoluteExpirationRelativeToNow: TimeSpan.FromMinutes( 10 ) ) );

        // Act
        var first = await RunAsync( provider, command );

        clock.UtcNow += TimeSpan.FromMinutes( 5 );
        var beforeExpiration = await RunAsync( provider, command );

        clock.UtcNow += TimeSpan.FromMinutes( 6 );
        var afterExpiration = await RunAsync( provider, command );

        // Assert
        Assert.AreEqual( 1, first );
        Assert.AreEqual( 1, beforeExpiration );
        Assert.AreEqual( 2, afterExpiration );
    }

    [TestMethod]
    public async Task Should_CacheResult_WhenNoSettingsArePassed()
    {
        // Arrange
        var calls = 0;

        var command = PipelineFactory
            .Start<string>()
            .PipeCacheAsync( ( ctx, arg ) => Task.FromResult( ++calls ) )
            .Build();

        using var provider = CreateProvider( null, services => services.AddPipelineDefaultCacheSettings() );

        // Act
        var first = await RunAsync( provider, command );

        provider.GetRequiredService<IMemoryCache>().Remove( "test" ); // eviction runs the callbacks
        var second = await RunAsync( provider, command );
        var third = await RunAsync( provider, command );

        // Assert
        Assert.AreEqual( 1, first );
        Assert.AreEqual( 2, second );
        Assert.AreEqual( 2, third );
        Assert.IsEmpty( provider.GetRequiredService<IOptions<PipelineMemoryCacheOptions>>().Value.PostEvictionCallbacks );
    }

    [TestMethod]
    public async Task Should_PassSettingsToOptionsCallback_WhenAllAreSet()
    {
        // Arrange
        var absolute = DateTimeOffset.UtcNow.AddHours( 1 );
        var evicted = new TaskCompletionSource<object>( TaskCreationOptions.RunContinuationsAsynchronously );
        var callback = new PostEvictionCallbackRegistration
        {
            EvictionCallback = ( key, _, _, _ ) => evicted.TrySetResult( key )
        };

        PipelineMemoryCacheOptions? seen = null;

        var command = PipelineFactory
            .Start<string>()
            .PipeCache( ( ctx, arg ) => arg.Length, ( arg, options ) =>
            {
                seen = options;
                options.Key = arg;
                return options;
            } )
            .Build();

        using var provider = CreateProvider( null, services => services.AddPipelineDefaultCacheSettings(
            absolute, TimeSpan.FromMinutes( 30 ), CacheItemPriority.High, callback ) );

        // Act
        await RunAsync( provider, command );
        provider.GetRequiredService<IMemoryCache>().Remove( "test" );
        var evictedKey = await evicted.Task.WaitAsync( TimeSpan.FromSeconds( 10 ) );

        // Assert
        Assert.IsNotNull( seen );
        Assert.AreEqual( absolute, seen.AbsoluteExpiration );
        Assert.AreEqual( TimeSpan.FromMinutes( 30 ), seen.AbsoluteExpirationRelativeToNow );
        Assert.AreEqual( CacheItemPriority.High, seen.Priority );
        Assert.AreEqual( "test", evictedKey );
    }

    private static Task<int> RunAsync( IServiceProvider provider, FunctionAsync<string, int> command )
    {
        // the factory is one per process; reset it so that this test's container is used
        var factory = PipelineContextFactory.CreateFactory( provider, true );
        return command( factory.Create( Substitute.For<ILogger>() ), "test" );
    }

    private static ServiceProvider CreateProvider( ISystemClock? clock, Action<IServiceCollection> configure )
    {
        var services = new ServiceCollection();

        services.AddMemoryCache( options => options.Clock = clock );
        configure( services );

        return services.BuildServiceProvider();
    }

    private class TestSystemClock : ISystemClock
    {
        public DateTimeOffset UtcNow { get; set; }
    }
}
