using System.Threading.Tasks;
using Hyperbee.Pipeline.Commands;
using Hyperbee.Pipeline.Context;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Hyperbee.Pipeline.Tests;

[TestClass]
public class ComposedPipelineFactoryTests
{
    // Create

    [TestMethod]
    public async Task Create_should_nest_profiles_with_first_outermost()
    {
        var factory = new TestFactory( new MarkProfile( "a" ), new MarkProfile( "b" ) );

        var command = factory.Create<string, string>( builder => builder
            .Pipe( ( ctx, arg ) => arg + "1" )
            .Pipe( ( ctx, arg ) => arg + "2" )
        );

        var result = await command( new PipelineContext(), "" );

        // wraps surround the pipeline; hooks surround each step
        Assert.AreEqual( "<a<b(a(b1b)a)(a(b2b)a)b>a>", result );
    }

    [TestMethod]
    public async Task Create_should_work_without_profiles()
    {
        var command = new TestFactory().Create<string, string>( builder => builder.Pipe( ( ctx, arg ) => arg + "1" ) );

        Assert.AreEqual( "1", await command( new PipelineContext(), "" ) );
    }

    [TestMethod]
    public async Task Create_should_support_value_type_output_when_wrap_short_circuits()
    {
        var command = new TestFactory( new ShortCircuitProfile() )
            .Create<string, int>( builder => builder.Pipe( ( ctx, arg ) => 5 ) );

        var context = new PipelineContext();
        var result = await command( context, "" );

        Assert.AreEqual( 0, result );
        Assert.IsNull( context.Exception );
    }

    [TestMethod]
    public async Task Create_should_support_existing_middleware_provider_in_profile()
    {
        var command = new TestFactory( new MarkProfile( "a" ), new ProviderProfile( new TestProvider() ) )
            .Create<string, string>( builder => builder.Pipe( ( ctx, arg ) => arg + "1" ) );

        Assert.AreEqual( "<a[(a{1}a)]a>", await command( new PipelineContext(), "" ) );
    }

    [TestMethod]
    public void Create_should_throw_when_configure_is_null()
    {
        Assert.ThrowsExactly<ArgumentNullException>( () => new TestFactory().Create<string, string>( null ) );
    }

    [TestMethod]
    public void Constructor_should_throw_when_profile_is_null()
    {
        Assert.ThrowsExactly<ArgumentException>( () => new TestFactory( new MarkProfile( "a" ), null ) );
    }

    // CreateProcedure

    [TestMethod]
    public async Task CreateProcedure_should_apply_profiles()
    {
        var log = new List<string>();
        var command = new TestFactory( new LogProfile( log, "a" ), new LogProfile( log, "b" ) )
            .CreateProcedure<string, string>( builder => builder.Call( ( ctx, arg ) => log.Add( arg ) ) );

        await command( new PipelineContext(), "step" );

        CollectionAssert.AreEqual( new[] { "a begin", "b begin", "step", "b end", "a end" }, log );
    }

    // Dependency injection

    [TestMethod]
    public async Task Command_should_use_profiles_from_injected_factory()
    {
        using var root = CreateServices().BuildServiceProvider( ValidateAll );
        using var scope = root.CreateScope();

        var result = await scope.ServiceProvider.GetRequiredService<IWriteCommand>().ExecuteAsync( "" );

        Assert.IsTrue( result.Context.Success );
        Assert.AreEqual( "<event<db1db>event>", result.Result );
    }

    [TestMethod]
    public async Task Command_should_use_substituted_profile()
    {
        var services = CreateServices();
        services.AddScoped<EventProfile, LocalEventProfile>();

        using var root = services.BuildServiceProvider( ValidateAll );
        using var scope = root.CreateScope();

        var result = await scope.ServiceProvider.GetRequiredService<IWriteCommand>().ExecuteAsync( "" );

        Assert.AreEqual( "<local<db1db>local>", result.Result );
    }

    private static readonly ServiceProviderOptions ValidateAll = new() { ValidateScopes = true, ValidateOnBuild = true };

    private static ServiceCollection CreateServices()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddPipeline();
        services.AddScoped<ScopedDependency>();
        services.AddScoped<EventProfile>();
        services.AddScoped<DbProfile>();
        services.AddScoped<IWritePipelineFactory, WritePipelineFactory>();
        services.AddTransient<IWriteCommand, WriteCommand>();
        return services;
    }

    // Test types

    private static MiddlewareAsync<TStart, TOutput> Surround<TStart, TOutput>( string before, string after ) =>
        async ( context, argument, next ) =>
        {
            var result = await next( context, (TStart) (object) $"{argument}{before}" );
            return (TOutput) (object) $"{result}{after}";
        };

    private class TestFactory( params PipelineProfile[] profiles ) : ComposedPipelineFactory( profiles );

    private class MarkProfile( string name ) : PipelineProfile
    {
        public override IPipelineStartBuilder<TStart, TStart> OnStart<TStart>( IPipelineStartBuilder<TStart, TStart> builder ) =>
            builder.HookAsync( Surround<object, object>( $"({name}", $"{name})" ) );

        public override IPipelineBuilder<TStart, TOutput> OnBuild<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder ) =>
            builder.WrapAsync( Surround<TStart, TOutput>( $"<{name}", $"{name}>" ) );
    }

    private class LogProfile( List<string> log, string name ) : PipelineProfile
    {
        public override IPipelineBuilder<TStart, TOutput> OnBuild<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder ) =>
            builder.WrapAsync( async ( context, argument, next ) =>
            {
                log.Add( $"{name} begin" );
                var result = await next( context, argument );
                log.Add( $"{name} end" );
                return result;
            } );
    }

    private class ShortCircuitProfile : PipelineProfile
    {
        public override IPipelineBuilder<TStart, TOutput> OnBuild<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder ) =>
            builder.WrapAsync( ( context, argument, next ) => Task.FromResult<TOutput>( default ) );
    }

    private class ProviderProfile( IPipelineMiddlewareProvider provider ) : PipelineProfile
    {
        public override IPipelineStartBuilder<TStart, TStart> OnStart<TStart>( IPipelineStartBuilder<TStart, TStart> builder ) =>
            builder.UseHooks( provider );

        public override IPipelineBuilder<TStart, TOutput> OnBuild<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder ) =>
            builder.UseWraps( provider );
    }

    private class TestProvider : IPipelineMiddlewareProvider
    {
        public IEnumerable<MiddlewareAsync<object, object>> Hooks => [Surround<object, object>( "{", "}" )];
        public IEnumerable<MiddlewareAsync<object, object>> Wraps => [Surround<object, object>( "[", "]" )];
    }

    private class ScopedDependency;

    private class EventProfile : PipelineProfile
    {
        protected virtual string Name => "event";

        public override IPipelineBuilder<TStart, TOutput> OnBuild<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder ) =>
            builder.WrapAsync( Surround<TStart, TOutput>( $"<{Name}", $"{Name}>" ) );
    }

    private class LocalEventProfile : EventProfile
    {
        protected override string Name => "local";
    }

    private class DbProfile( ScopedDependency dependency ) : PipelineProfile
    {
        public override IPipelineBuilder<TStart, TOutput> OnBuild<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder )
        {
            Assert.IsNotNull( dependency );
            return builder.WrapAsync( Surround<TStart, TOutput>( "<db", "db>" ) );
        }
    }

    private interface IWritePipelineFactory : IPipelineFactory;

    private class WritePipelineFactory( EventProfile events, DbProfile db )
        : ComposedPipelineFactory( events, db ), IWritePipelineFactory;

    private interface IWriteCommand : ICommandFunction<string, string>;

    private class WriteCommand( IWritePipelineFactory pipelines, IPipelineContextFactory contextFactory, ILogger<WriteCommand> logger )
        : CommandFunction<string, string>( contextFactory, logger ), IWriteCommand
    {
        protected override FunctionAsync<string, string> CreatePipeline() =>
            pipelines.Create<string, string>( builder => builder.Pipe( ( ctx, arg ) => arg + "1" ) );
    }
}
