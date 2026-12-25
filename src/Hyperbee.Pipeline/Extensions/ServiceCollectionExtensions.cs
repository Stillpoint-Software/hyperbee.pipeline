using Hyperbee.Pipeline.Context;
using Microsoft.Extensions.DependencyInjection;

// ReSharper disable CheckNamespace
namespace Hyperbee.Pipeline;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddPipeline( this IServiceCollection services, bool includeAllServices = false, Action<PipelineOptions> configure = null )
    {
        return services.AddSingleton( serviceProvider =>
        {
            var factoryServices = includeAllServices ? serviceProvider : null; // use application wide service provider, or none

            var options = new PipelineOptions();
            configure?.Invoke( options );

            return PipelineContextFactory.CreateFactory( factoryServices, options: options );
        } );
    }

    public static IServiceCollection AddPipeline( this IServiceCollection services, Action<IServiceCollection, IServiceProvider> implementationFactory, Action<PipelineOptions> configure = null )
    {
        ArgumentNullException.ThrowIfNull( implementationFactory );

        return services.AddSingleton( serviceProvider =>
        {
            var factoryServices = new ServiceCollection(); // use a specialized factory services container
            implementationFactory( factoryServices, serviceProvider );

            var options = new PipelineOptions();
            configure?.Invoke( options );

            return PipelineContextFactory.CreateFactory( factoryServices.BuildServiceProvider(), options: options );
        } );
    }

    /// <summary>
    /// Registers a pipeline profile.
    /// </summary>
    /// <typeparam name="TProfile">The profile type.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <param name="lifetime">The lifetime of the profile. The default is transient.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddPipelineProfile<TProfile>( this IServiceCollection services, ServiceLifetime lifetime = ServiceLifetime.Transient )
        where TProfile : PipelineProfile
    {
        return services.AddPipelineProfile<TProfile, TProfile>( lifetime );
    }

    /// <summary>
    /// Registers a derived profile in place of the profile that pipeline factories depend on.
    /// </summary>
    /// <typeparam name="TProfile">The profile type that pipeline factories depend on.</typeparam>
    /// <typeparam name="TImplementation">The derived profile type to use.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <param name="lifetime">The lifetime of the profile. The default is transient.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddPipelineProfile<TProfile, TImplementation>( this IServiceCollection services, ServiceLifetime lifetime = ServiceLifetime.Transient )
        where TProfile : PipelineProfile
        where TImplementation : TProfile
    {
        services.Add( new ServiceDescriptor( typeof( TProfile ), typeof( TImplementation ), lifetime ) );
        return services;
    }

    /// <summary>
    /// Registers a pipeline factory composed from profiles.
    /// </summary>
    /// <typeparam name="TFactory">The factory interface that commands inject.</typeparam>
    /// <typeparam name="TImplementation">The factory type.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <param name="lifetime">The lifetime of the factory. The default is transient.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddPipelineFactory<TFactory, TImplementation>( this IServiceCollection services, ServiceLifetime lifetime = ServiceLifetime.Transient )
        where TFactory : class, IComposedPipelineFactory
        where TImplementation : class, TFactory
    {
        services.Add( new ServiceDescriptor( typeof( TFactory ), typeof( TImplementation ), lifetime ) );
        return services;
    }

    // Proxy a service description from the root container.
    //
    // If a service has already been defined in the root container, and we want to expose it
    // to the service factory, register a service description that requests the service
    // directly from the root container. This is especially important for singleton services.

    public static IServiceCollection ProxyService<TService>( this IServiceCollection services, IServiceProvider rootProvider )
        where TService : class
    {
        return services.AddTransient( _ => rootProvider.GetService<TService>() );
    }
}
