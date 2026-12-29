using System.ComponentModel.Design;
using Hyperbee.Pipeline.Context;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using NSubstitute;

namespace Hyperbee.Pipeline.Caching.Tests;

// AddMemoryCache and AddDistributedMemoryCache enable IOptions<T>, which hands every
// call the same options instance. These tests register one the same way.
[TestClass]
public class PipelineCacheOptionsIsolationTests
{
    [TestMethod]
    public async Task Should_NotShareResults_WhenDistributedCallsOverlap()
    {
        // Arrange
        var factory = CreateContextFactory( out _ );
        var logger = Substitute.For<ILogger>();

        var aliceStarted = new TaskCompletionSource();
        var releaseAlice = new TaskCompletionSource();

        var command = PipelineFactory
            .Start<string>()
            .PipeDistributedCacheAsync( async ( ctx, user ) =>
            {
                if ( user == "alice" )
                {
                    aliceStarted.TrySetResult();
                    await releaseAlice.Task;
                }

                return $"data for {user}";
            } )
            .Build();

        // Act: bob runs while alice is still computing, then alice stores its result
        var alice = command( factory.Create( logger ), "alice" );
        await aliceStarted.Task;

        var bob = await command( factory.Create( logger ), "bob" );

        releaseAlice.SetResult();
        var aliceResult = await alice;

        var bobAgain = await command( factory.Create( logger ), "bob" );
        var aliceAgain = await command( factory.Create( logger ), "alice" );

        // Assert
        Assert.AreEqual( "data for bob", bob );
        Assert.AreEqual( "data for alice", aliceResult );
        Assert.AreEqual( "data for bob", bobAgain );
        Assert.AreEqual( "data for alice", aliceAgain );
    }

    [TestMethod]
    [DataRow( false )]
    [DataRow( true )]
    public async Task Should_NotShareResults_WhenMemoryCallsOverlap( bool useAsync )
    {
        // Arrange: bob sets its key between alice's options callback setting a key and returning
        var factory = CreateContextFactory( out _ );
        var logger = Substitute.For<ILogger>();

        using var aliceKeySet = new ManualResetEventSlim();
        using var bobDone = new ManualResetEventSlim();

        PipelineMemoryCacheOptions SetKey( string user, PipelineMemoryCacheOptions options )
        {
            options.Key = user;

            if ( user == "alice" && !bobDone.IsSet )
            {
                aliceKeySet.Set();
                bobDone.Wait( TimeSpan.FromSeconds( 30 ) );
            }

            return options;
        }

        var start = PipelineFactory.Start<string>();

        var command = useAsync
            ? start.PipeCacheAsync( ( ctx, user ) => Task.FromResult( $"data for {user}" ), SetKey ).Build()
            : start.PipeCache( ( ctx, user ) => $"data for {user}", SetKey ).Build();

        // Act
        var alice = Task.Run( () => command( factory.Create( logger ), "alice" ) );
        Assert.IsTrue( aliceKeySet.Wait( TimeSpan.FromSeconds( 30 ) ) );

        var bob = await command( factory.Create( logger ), "bob" );
        bobDone.Set();

        // Assert
        Assert.AreEqual( "data for bob", bob );
        Assert.AreEqual( "data for alice", await alice );
    }

    [TestMethod]
    public async Task Should_KeepConfiguredDefaults_AndNotChangeThem_WhenUsingMemoryCache()
    {
        // Arrange
        var factory = CreateContextFactory( out var services );
        var logger = Substitute.For<ILogger>();

        var defaults = services.Memory;
        var absolute = DateTimeOffset.UtcNow.AddHours( 1 );
        var token = new CancellationChangeToken( CancellationToken.None );
        var callback = new PostEvictionCallbackRegistration();

        defaults.AbsoluteExpiration = absolute;
        defaults.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes( 30 );
        defaults.SlidingExpiration = TimeSpan.FromMinutes( 5 );
        defaults.Priority = CacheItemPriority.High;
        defaults.Size = 3;
        defaults.ExpirationTokens.Add( token );
        defaults.PostEvictionCallbacks.Add( callback );

        var checkedDefaults = false;

        var command = PipelineFactory
            .Start<string>()
            .PipeCache( ( ctx, arg ) => arg.Length, ( arg, options ) =>
            {
                Assert.AreEqual( absolute, options.AbsoluteExpiration );
                Assert.AreEqual( TimeSpan.FromMinutes( 30 ), options.AbsoluteExpirationRelativeToNow );
                Assert.AreEqual( TimeSpan.FromMinutes( 5 ), options.SlidingExpiration );
                Assert.AreEqual( CacheItemPriority.High, options.Priority );
                Assert.AreEqual( 3L, options.Size );
                Assert.AreSame( token, options.ExpirationTokens.Single() );
                Assert.AreSame( callback, options.PostEvictionCallbacks.Single() );
                checkedDefaults = true;

                options.Key = arg;
                options.SlidingExpiration = TimeSpan.FromSeconds( 1 );
                options.Priority = CacheItemPriority.Low;
                options.ExpirationTokens.Clear();
                options.PostEvictionCallbacks.Clear();
                return options;
            } )
            .Build();

        // Act
        var result = await command( factory.Create( logger ), "test" );

        // Assert
        Assert.AreEqual( 4, result );
        Assert.IsTrue( checkedDefaults );
        Assert.IsNull( defaults.Key );
        Assert.AreEqual( TimeSpan.FromMinutes( 5 ), defaults.SlidingExpiration );
        Assert.AreEqual( CacheItemPriority.High, defaults.Priority );
        Assert.HasCount( 1, defaults.ExpirationTokens );
        Assert.HasCount( 1, defaults.PostEvictionCallbacks );
    }

    [TestMethod]
    public async Task Should_KeepConfiguredDefaults_AndNotChangeThem_WhenUsingDistributedCache()
    {
        // Arrange
        var factory = CreateContextFactory( out var services );
        var logger = Substitute.For<ILogger>();

        var defaults = services.Distributed;
        var absolute = DateTimeOffset.UtcNow.AddHours( 1 );

        defaults.AbsoluteExpiration = absolute;
        defaults.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes( 30 );
        defaults.SlidingExpiration = TimeSpan.FromMinutes( 5 );

        var checkedDefaults = false;

        var command = PipelineFactory
            .Start<string>()
            .PipeDistributedCacheAsync( ( ctx, arg ) => Task.FromResult( arg.Length ), ( arg, options ) =>
            {
                Assert.AreEqual( absolute, options.AbsoluteExpiration );
                Assert.AreEqual( TimeSpan.FromMinutes( 30 ), options.AbsoluteExpirationRelativeToNow );
                Assert.AreEqual( TimeSpan.FromMinutes( 5 ), options.SlidingExpiration );
                checkedDefaults = true;

                options.Key = arg;
                options.SlidingExpiration = TimeSpan.FromSeconds( 1 );
                return options;
            } )
            .Build();

        // Act
        var result = await command( factory.Create( logger ), "test" );

        // Assert
        Assert.AreEqual( 4, result );
        Assert.IsTrue( checkedDefaults );
        Assert.IsNull( defaults.Key );
        Assert.AreEqual( TimeSpan.FromMinutes( 5 ), defaults.SlidingExpiration );
    }

    private static IPipelineContextFactory CreateContextFactory(
        out (PipelineMemoryCacheOptions Memory, PipelineDistributedCacheOptions Distributed) defaults )
    {
        defaults = (new PipelineMemoryCacheOptions(), new PipelineDistributedCacheOptions());

        var container = new ServiceContainer();

        container.AddService( typeof( IMemoryCache ), new MemoryCache( new MemoryCacheOptions() ) );
        container.AddService( typeof( IOptions<PipelineMemoryCacheOptions> ), Options.Create( defaults.Memory ) );

        container.AddService(
            typeof( IDistributedCache ),
            new MemoryDistributedCache( Options.Create( new MemoryDistributedCacheOptions() ) ) );
        container.AddService( typeof( IOptions<PipelineDistributedCacheOptions> ), Options.Create( defaults.Distributed ) );

        return PipelineContextFactory.CreateFactory( container, true );
    }
}
