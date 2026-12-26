using System.ComponentModel.Design;
using Hyperbee.Pipeline.Context;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Internal;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Hyperbee.Pipeline.Caching.Tests;

[TestClass]
public class PipelineMemoryCachingTests
{

    [TestMethod]
    public async Task Should_ReturnDifferentResults_WhenUsingDefaultKeys()
    {
        // Arrange
        var command = PipelineFactory
            .Start<string>()
            .PipeCacheAsync( ComplexAsync )
            .Build();

        var factory = CreateContextFactory();
        var logger = Substitute.For<ILogger>();

        // Act
        var result1 = await command( factory.Create( logger ), "test" );
        var result2 = await command( factory.Create( logger ), "test" );
        var result3 = await command( factory.Create( logger ), "test more" );

        // Assert
        Assert.AreEqual( 4, result1 );
        Assert.AreEqual( 4, result2 );
        Assert.AreEqual( 9, result3 );
    }

    [TestMethod]
    public async Task Should_ReturnDifferentResults_WhenUsingDefaultKeys_NonAsync()
    {
        // Arrange
        var command = PipelineFactory
            .Start<string>()
            .PipeCache( Complex )
            .Build();

        var factory = CreateContextFactory();
        var logger = Substitute.For<ILogger>();

        // Act
        var result1 = await command( factory.Create( logger ), "test" );
        var result2 = await command( factory.Create( logger ), "test" );
        var result3 = await command( factory.Create( logger ), "test more" );

        // Assert
        Assert.AreEqual( 4, result1 );
        Assert.AreEqual( 4, result2 );
        Assert.AreEqual( 9, result3 );
    }

    [TestMethod]
    public async Task Should_ReturnDifferentResults_WhenUsingDefaultKeys_WithNestedAsyncPipeline()
    {
        // Arrange
        var command = PipelineFactory
            .Start<string>()
            .PipeCacheAsync( b => b
                .PipeAsync( ComplexAsync )
                .Pipe( ( ctx, arg ) => arg + 100 ) )
            .Build();

        var factory = CreateContextFactory();
        var logger = Substitute.For<ILogger>();

        // Act
        var result1 = await command( factory.Create( logger ), "test async" );
        var result2 = await command( factory.Create( logger ), "test async" );
        var result3 = await command( factory.Create( logger ), "test async more" );

        // Assert
        Assert.AreEqual( 110, result1 );
        Assert.AreEqual( 110, result2 );
        Assert.AreEqual( 115, result3 );
    }

    [TestMethod]
    public async Task Should_ReturnDifferentResults_WhenUsingDefaultKeys_WithNestedPipeline()
    {
        // Arrange
        var command = PipelineFactory
            .Start<string>()
            .PipeCache( b => b
                .Pipe( Complex )
                .Pipe( ( ctx, arg ) => arg + 100 ) )
            .Build();

        var factory = CreateContextFactory();
        var logger = Substitute.For<ILogger>();

        // Act
        var result1 = await command( factory.Create( logger ), "test" );
        var result2 = await command( factory.Create( logger ), "test" );
        var result3 = await command( factory.Create( logger ), "test more" );

        // Assert
        Assert.AreEqual( 104, result1 );
        Assert.AreEqual( 104, result2 );
        Assert.AreEqual( 109, result3 );
    }

    [TestMethod]
    public async Task Should_ReturnDifferentResults_WhenUsingCustomKeys()
    {
        // Arrange
        var command = PipelineFactory
            .Start<(string Tenant, string Value)>()
            .PipeCacheAsync( ComplexAsync,
                ( input, options ) =>
                {
                    options.Key = $"custom/{input.Tenant}/{input.Value}";
                    options.AbsoluteExpiration = DateTimeOffset.Now + TimeSpan.FromMilliseconds( 200 );
                    return options;
                } )
            .Build();

        var factory = CreateContextFactory();
        var logger = Substitute.For<ILogger>();

        // Act
        var result1 = await command( factory.Create( logger ), ("CompanyA", "test company") );
        var result2 = await command( factory.Create( logger ), ("OrganizationB", "test organization") );

        // Assert
        Assert.AreEqual( 12, result1 );
        Assert.AreEqual( 17, result2 );
    }

    [TestMethod]
    public async Task Should_ReturnDifferentResults_WhenCacheExpires()
    {
        // Arrange
        var startTime = DateTimeOffset.UtcNow;
        var expireTime = startTime + TimeSpan.FromMinutes( 10 );

        var clock = new TestSystemClock { UtcNow = startTime };
        var command = PipelineFactory
            .Start<string>()
            .PipeCacheAsync( ComplexAsync,
                ( input, options ) =>
                {
                    options.Key = "TESTING_EXPIRING";
                    options.SetAbsoluteExpiration( expireTime );
                    options.RegisterPostEvictionCallback( ( key, value, reason, state ) =>
                    {
                        Console.WriteLine( $"{key}, {value}, {reason}, {state}" );
                    } );
                    return options;
                } )
            .Build();


        var factory = CreateContextFactory( clock );
        var logger = Substitute.For<ILogger>();

        // Act
        var result1 = await command( factory.Create( logger ), "testing" );
        var result2 = await command( factory.Create( logger ), "testing more" );

        clock.UtcNow += TimeSpan.FromMinutes( 20 ); // Fast-forward time by 20 minutes

        var result3 = await command( factory.Create( logger ), "testing more again" );

        // Assert
        Assert.AreEqual( 7, result1 );
        Assert.AreEqual( 7, result2 );
        Assert.AreEqual( 18, result3 );
    }

    [TestMethod]
    public async Task Should_ReturnSameResults_WhenUsingSameKeys()
    {
        // Arrange
        var command = PipelineFactory
            .Start<string>()
            .PipeCacheAsync( ComplexAsync,
                ( _, options ) =>
                {
                    options.Key = "USING_SAME_KEY";
                    return options;
                } )
            .Build();

        var factory = CreateContextFactory();
        var logger = Substitute.For<ILogger>();

        // Act
        var result1 = await command( factory.Create( logger ), "a" );
        var result2 = await command( factory.Create( logger ), "bc" );

        // Assert
        Assert.AreEqual( 1, result1 );
        Assert.AreEqual( 1, result2 ); // same as previous
    }

    [TestMethod]
    public async Task Should_NotCacheResult_WhenNestedPipelineIsCanceled_NonAsync()
    {
        // Arrange
        var allowed = false;
        var calls = 0;

        var command = PipelineFactory
            .Start<string>()
            .PipeCache( b => b
                .Call( ( ctx, _ ) =>
                {
                    calls++;

                    if ( !allowed )
                        ctx.CancelAfter();
                } )
                .Pipe( Complex )
                .Pipe( ( ctx, arg ) => $"length {arg}" ) )
            .Build();

        var factory = CreateContextFactory();
        var logger = Substitute.For<ILogger>();

        // Act
        var deniedContext = factory.Create( logger );
        await command( deniedContext, "test" );

        allowed = true;
        var result1 = await command( factory.Create( logger ), "test" );
        var result2 = await command( factory.Create( logger ), "test" );

        // Assert
        Assert.IsTrue( deniedContext.IsCanceled );
        Assert.IsNull( deniedContext.Exception );
        Assert.AreEqual( "length 4", result1 );
        Assert.AreEqual( "length 4", result2 );
        Assert.AreEqual( 2, calls ); // the denied call and the first allowed call; the last is a cache hit
    }

    [TestMethod]
    public async Task Should_NotCacheResult_WhenNestedPipelineIsCanceled()
    {
        // Arrange
        var allowed = false;
        var calls = 0;

        var command = PipelineFactory
            .Start<string>()
            .PipeCacheAsync( b => b
                .Call( ( ctx, _ ) =>
                {
                    calls++;

                    if ( !allowed )
                        ctx.CancelAfter();
                } )
                .PipeAsync( ComplexAsync )
                .Pipe( ( ctx, arg ) => $"length {arg}" ) )
            .Build();

        var factory = CreateContextFactory();
        var logger = Substitute.For<ILogger>();

        // Act
        var deniedContext = factory.Create( logger );
        await command( deniedContext, "test" );

        allowed = true;
        var result1 = await command( factory.Create( logger ), "test" );
        var result2 = await command( factory.Create( logger ), "test" );

        // Assert
        Assert.IsTrue( deniedContext.IsCanceled );
        Assert.IsNull( deniedContext.Exception );
        Assert.AreEqual( "length 4", result1 );
        Assert.AreEqual( "length 4", result2 );
        Assert.AreEqual( 2, calls ); // the denied call and the first allowed call; the last is a cache hit
    }

    [TestMethod]
    public async Task Should_NotCacheResult_WhenCachedCommandIsCanceled()
    {
        // Arrange
        var allowed = false;

        var inner = PipelineFactory
            .Start<string>()
            .Call( ( ctx, _ ) =>
            {
                if ( !allowed )
                    ctx.CancelAfter();
            } )
            .Pipe( ( ctx, arg ) => $"value {arg}" )
            .Build();

        var command = PipelineFactory
            .Start<string>()
            .PipeCacheAsync( inner )
            .Build();

        var factory = CreateContextFactory();
        var logger = Substitute.For<ILogger>();

        // Act
        var deniedContext = factory.Create( logger );
        await command( deniedContext, "test" );

        allowed = true;
        var result = await command( factory.Create( logger ), "test" );

        // Assert
        Assert.IsTrue( deniedContext.IsCanceled );
        Assert.IsNull( deniedContext.Exception );
        Assert.AreEqual( "value test", result );
    }

    [TestMethod]
    public async Task Should_NotCacheResult_WhenCachedCommandFails_WithoutHaltOnError_NonAsync()
    {
        // Arrange
        var fail = true;

        var inner = PipelineFactory
            .Start<string>()
            .Pipe( ( ctx, arg ) => fail ? throw new InvalidOperationException( "failed" ) : $"value {arg}" )
            .Build();

        var command = PipelineFactory
            .Start<string>()
            .PipeCache( b => b.PipeAsync( inner ) )
            .Build();

        var factory = CreateContextFactory( options: new PipelineOptions { HaltOnError = false } );
        var logger = Substitute.For<ILogger>();

        // Act
        var failedContext = factory.Create( logger );
        await command( failedContext, "test" );

        fail = false;
        var result = await command( factory.Create( logger ), "test" );

        // Assert
        Assert.IsInstanceOfType<InvalidOperationException>( failedContext.Exception );
        Assert.IsFalse( failedContext.IsCanceled );
        Assert.AreEqual( "value test", result );
    }

    [TestMethod]
    public async Task Should_NotCacheResult_WhenCachedCommandFails_WithoutHaltOnError()
    {
        // Arrange
        var fail = true;

        var inner = PipelineFactory
            .Start<string>()
            .Pipe( ( ctx, arg ) => fail ? throw new InvalidOperationException( "failed" ) : $"value {arg}" )
            .Build();

        var command = PipelineFactory
            .Start<string>()
            .PipeCacheAsync( inner )
            .Build();

        var factory = CreateContextFactory( options: new PipelineOptions { HaltOnError = false } );
        var logger = Substitute.For<ILogger>();

        // Act
        var failedContext = factory.Create( logger );
        await command( failedContext, "test" );

        fail = false;
        var result = await command( factory.Create( logger ), "test" );

        // Assert
        Assert.IsInstanceOfType<InvalidOperationException>( failedContext.Exception );
        Assert.IsFalse( failedContext.IsCanceled );
        Assert.AreEqual( "value test", result );
    }

    private static Task<int> ComplexAsync( IPipelineContext context, string argument ) =>
        Task.FromResult( argument.Length );

    private static Task<int> ComplexAsync( IPipelineContext context, (string Tenant, string Value) argument ) =>
        Task.FromResult( argument.Value.Length );

    private static int Complex( IPipelineContext context, string argument ) => argument.Length;

    private static IPipelineContextFactory CreateContextFactory( ISystemClock? clock = null, PipelineOptions? options = null )
    {
        clock ??= new TestSystemClock { UtcNow = DateTimeOffset.UtcNow };
        var container = new ServiceContainer();

        container.AddService(
            typeof( IMemoryCache ),
            new MemoryCache( new MemoryCacheOptions
            {
                Clock = clock,
                ExpirationScanFrequency = TimeSpan.FromMilliseconds( 100 ),
                TrackLinkedCacheEntries = false
            } ) );

        container.AddService(
            typeof( PipelineMemoryCacheOptions ),
            new PipelineMemoryCacheOptions()
        );

        return PipelineContextFactory.CreateFactory( container, true, options );
    }

    public class TestSystemClock : ISystemClock
    {
        public DateTimeOffset UtcNow { get; set; }
    }
}
