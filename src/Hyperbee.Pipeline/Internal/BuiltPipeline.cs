using System.Diagnostics;
using Hyperbee.Pipeline.Context;
using Hyperbee.Pipeline.Data;

namespace Hyperbee.Pipeline.Internal;

// The outermost function of a pipeline. It is a class and not a closure so that a debugger, and
// PipelineDescriptionExtensions, can get from the delegate to the steps.

[DebuggerDisplay( "Pipeline ({Steps.Count} steps)" )]
internal sealed class BuiltPipeline<TStart, TOutput>( FunctionAsync<TStart, TOutput> function, StepNode lastStep ) : IStepSource
{
    [DebuggerBrowsable( DebuggerBrowsableState.Never )]
    StepNode IStepSource.LastStep => lastStep;

    public IReadOnlyList<PipelineStep> Steps => StepNode.ToSteps( lastStep );

    public async Task<TOutput> InvokeAsync( IPipelineContext context, TStart argument )
    {
        try
        {
            var result = await function( context, argument ).ConfigureAwait( false );

            if ( context.CancellationToken.IsCancellationRequested )
                return Converter.TryConvertTo<TOutput>( context.CancellationValue, out var converted ) ? converted : default;

            return result;
        }
        catch ( Exception ex )
        {
            HandleException( context, ex );

            if ( context.Throws )
                throw;
        }

        return default;
    }

    public async Task InvokeProcedureAsync( IPipelineContext context, TStart argument )
    {
        try
        {
            await function( context, argument ).ConfigureAwait( false );
        }
        catch ( Exception ex )
        {
            HandleException( context, ex );

            if ( context.Throws )
                throw;
        }
    }

    private static void HandleException( IPipelineContext context, Exception ex )
    {
        context.Exception = ex;

        // Halt step progression on error by reusing the cancellation
        // short-circuit. The boundary still returns a result (no throw
        // unless context.Throws); IsError/Exception carry the diagnostic.
        if ( context.HaltOnError && !context.IsCanceled )
            context.CancelAfter();
    }
}
