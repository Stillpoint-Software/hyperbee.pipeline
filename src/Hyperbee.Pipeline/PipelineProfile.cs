namespace Hyperbee.Pipeline;

/// <summary>
/// Reusable middleware for a kind of command (default, database, HTTP, etc.) that can be composed
/// into pipelines by an <see cref="IComposedPipelineFactory"/>.
/// </summary>
/// <remarks>
/// The library does not include any profiles; derive one for each kind of command an application needs.
/// A profile can add one piece of middleware or several.
/// Override <see cref="OnStart{TStart}"/> to add hooks that surround each step,
/// <see cref="OnBuild{TStart, TOutput}"/> to add wraps that surround the whole pipeline, and
/// <see cref="OnAuthorize{TStart, TOutput}"/> to add checks that must pass before anything else runs. Each receives
/// the typed builder, so existing builder extension methods can be used directly. Profiles are resolved
/// from DI and can take constructor dependencies.
/// </remarks>
public abstract class PipelineProfile
{
    /// <summary>
    /// Called before any steps are added. Use this to add hooks.
    /// </summary>
    /// <typeparam name="TStart">The input type of the pipeline.</typeparam>
    /// <param name="builder">The pipeline start builder.</param>
    /// <returns>The pipeline start builder to continue with.</returns>
    public virtual IPipelineStartBuilder<TStart, TStart> OnStart<TStart>( IPipelineStartBuilder<TStart, TStart> builder ) => builder;

    /// <summary>
    /// Called after all steps are added. Use this to add wraps; the last wrap added is the outermost.
    /// </summary>
    /// <typeparam name="TStart">The input type of the pipeline.</typeparam>
    /// <typeparam name="TOutput">The output type of the pipeline.</typeparam>
    /// <param name="builder">The pipeline builder.</param>
    /// <returns>The pipeline builder to continue with.</returns>
    public virtual IPipelineBuilder<TStart, TOutput> OnBuild<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder ) => builder;

    /// <summary>
    /// Called after <see cref="OnBuild{TStart, TOutput}"/> has been called on every profile. Use this to add authorization checks.
    /// </summary>
    /// <remarks>
    /// Wraps added here surround the wraps that every profile adds in <see cref="OnBuild{TStart, TOutput}"/>, whatever the order
    /// of the profiles. A check therefore runs before a wrap can return a cached result or begin a transaction.
    /// </remarks>
    /// <typeparam name="TStart">The input type of the pipeline.</typeparam>
    /// <typeparam name="TOutput">The output type of the pipeline.</typeparam>
    /// <param name="builder">The pipeline builder.</param>
    /// <returns>The pipeline builder to continue with.</returns>
    public virtual IPipelineBuilder<TStart, TOutput> OnAuthorize<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder ) => builder;
}
