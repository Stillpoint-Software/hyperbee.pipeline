namespace Hyperbee.Pipeline;

/// <summary>
/// Base class for pipeline factories that compose a fixed, ordered list of profiles.
/// </summary>
/// <remarks>
/// Profiles are applied in order, so the last profile is the outermost, as with chained <c>Hook</c> and
/// <c>Wrap</c> calls. Order applies among hooks and among wraps; hooks always run inside wraps, because
/// hooks surround each step and wraps surround the whole pipeline. Checks added in
/// <see cref="PipelineProfile.OnAuthorize{TStart, TOutput}"/> run before the wraps of every profile.
/// </remarks>
public abstract class ComposedPipelineFactory : IComposedPipelineFactory
{
    private readonly PipelineProfile[] _profiles;

    /// <summary>
    /// Initializes the factory with the profiles to apply.
    /// </summary>
    /// <param name="profiles">The profiles to apply, outermost last.</param>
    protected ComposedPipelineFactory( params PipelineProfile[] profiles )
    {
        ArgumentNullException.ThrowIfNull( profiles );

        if ( profiles.Any( profile => profile == null ) )
            throw new ArgumentException( "Profiles cannot contain null.", nameof( profiles ) );

        _profiles = profiles.ToArray();
    }

    /// <inheritdoc />
    public FunctionAsync<TStart, TOutput> Create<TStart, TOutput>(
        Func<IPipelineStartBuilder<TStart, TStart>, IPipelineBuilder<TStart, TOutput>> configure
    )
    {
        return Compose( configure ).Build();
    }

    /// <inheritdoc />
    public ProcedureAsync<TStart> CreateProcedure<TStart, TOutput>(
        Func<IPipelineStartBuilder<TStart, TStart>, IPipelineBuilder<TStart, TOutput>> configure
    )
    {
        return Compose( configure ).BuildAsProcedure();
    }

    private IPipelineBuilder<TStart, TOutput> Compose<TStart, TOutput>(
        Func<IPipelineStartBuilder<TStart, TStart>, IPipelineBuilder<TStart, TOutput>> configure
    )
    {
        ArgumentNullException.ThrowIfNull( configure );

        var start = PipelineFactory.Start<TStart>();

        foreach ( var profile in _profiles )
            start = profile.OnStart( start ) ?? throw NullResult( profile, nameof( PipelineProfile.OnStart ) );

        var builder = PipelineFactory.Configure( start, configure );

        foreach ( var profile in _profiles )
            builder = profile.OnBuild( builder ) ?? throw NullResult( profile, nameof( PipelineProfile.OnBuild ) );

        // a separate pass, so that checks are outside the wraps of every profile, whatever the profile order
        foreach ( var profile in _profiles )
            builder = profile.OnAuthorize( builder ) ?? throw NullResult( profile, nameof( PipelineProfile.OnAuthorize ) );

        return builder;
    }

    private static InvalidOperationException NullResult( PipelineProfile profile, string method ) =>
        new( $"Pipeline profile '{profile.GetType().FullName}' returned null from {method}." );
}
