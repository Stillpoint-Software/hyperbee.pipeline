namespace Hyperbee.Pipeline;

/// <summary>
/// An injectable factory that creates pipelines with cross-cutting middleware already applied.
/// </summary>
/// <remarks>
/// Derive an interface for each kind of command an application needs (e.g. <c>IDatabasePipelineFactory</c>) and
/// implement it with <see cref="ComposedPipelineFactory"/>. Commands choose their middleware by the factory they inject.
/// </remarks>
public interface IComposedPipelineFactory
{
    /// <summary>
    /// Creates a pipeline that returns a value.
    /// </summary>
    /// <typeparam name="TStart">The input type of the pipeline.</typeparam>
    /// <typeparam name="TOutput">The output type of the pipeline.</typeparam>
    /// <param name="configure">A function that configures the pipeline steps.</param>
    /// <returns>The built pipeline function.</returns>
    FunctionAsync<TStart, TOutput> Create<TStart, TOutput>(
        Func<IPipelineStartBuilder<TStart, TStart>, IPipelineBuilder<TStart, TOutput>> configure
    );

    /// <summary>
    /// Creates a pipeline that does not return a value.
    /// </summary>
    /// <typeparam name="TStart">The input type of the pipeline.</typeparam>
    /// <typeparam name="TOutput">The output type of the last step, which is discarded.</typeparam>
    /// <param name="configure">A function that configures the pipeline steps.</param>
    /// <returns>The built pipeline procedure.</returns>
    ProcedureAsync<TStart> CreateProcedure<TStart, TOutput>(
        Func<IPipelineStartBuilder<TStart, TStart>, IPipelineBuilder<TStart, TOutput>> configure
    );
}
