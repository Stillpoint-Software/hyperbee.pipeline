namespace Hyperbee.Pipeline;

/// <summary>
/// Base class for pipeline factories that compose a fixed, ordered list of profiles.
/// </summary>
/// <remarks>
/// The first profile is the outermost. Order applies among hooks and among wraps; hooks always run
/// inside wraps, because hooks surround each step and wraps surround the whole pipeline. Within a
/// profile the last wrap added is the outermost, as in any other pipeline.
/// </remarks>
public abstract class ComposedPipelineFactory : IPipelineFactory
{
    private readonly PipelineProfile[] _profiles;

    /// <summary>
    /// Initializes the factory with the profiles to apply.
    /// </summary>
    /// <param name="profiles">The profiles to apply, outermost first.</param>
    protected ComposedPipelineFactory( params PipelineProfile[] profiles )
    {
        ArgumentNullException.ThrowIfNull( profiles );

        if ( profiles.Any( profile => profile == null ) )
            throw new ArgumentException( "Profiles cannot contain null.", nameof( profiles ) );

        // builders nest later additions outside earlier ones, so apply the outermost profile last
        _profiles = Enumerable.Reverse( profiles ).ToArray();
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
            start = profile.OnStart( start );

        var builder = configure( start );

        foreach ( var profile in _profiles )
            builder = profile.OnBuild( builder );

        return builder;
    }
}
