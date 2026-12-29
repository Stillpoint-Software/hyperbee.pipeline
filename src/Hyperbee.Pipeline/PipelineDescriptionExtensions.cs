using System.Text;
using Hyperbee.Pipeline.Internal;

namespace Hyperbee.Pipeline;

/// <summary>
/// Extension methods that list the steps of a built pipeline, for debugging and tests.
/// </summary>
public static class PipelineDescriptionExtensions
{
    /// <summary>
    /// Returns the steps of the pipeline. The list is empty if the delegate was not created by a pipeline builder.
    /// </summary>
    public static IReadOnlyList<PipelineStep> GetSteps<TStart, TOutput>( this FunctionAsync<TStart, TOutput> pipeline ) => GetSteps( (Delegate) pipeline );

    /// <summary>
    /// Returns the steps of the pipeline. The list is empty if the delegate was not created by a pipeline builder.
    /// </summary>
    public static IReadOnlyList<PipelineStep> GetSteps<TStart>( this ProcedureAsync<TStart> pipeline ) => GetSteps( (Delegate) pipeline );

    /// <summary>
    /// Returns the steps of the pipeline as text, with one step on each line and nested steps indented.
    /// </summary>
    public static string Describe<TStart, TOutput>( this FunctionAsync<TStart, TOutput> pipeline ) => Describe( GetSteps( (Delegate) pipeline ) );

    /// <summary>
    /// Returns the steps of the pipeline as text, with one step on each line and nested steps indented.
    /// </summary>
    public static string Describe<TStart>( this ProcedureAsync<TStart> pipeline ) => Describe( GetSteps( (Delegate) pipeline ) );

    private static IReadOnlyList<PipelineStep> GetSteps( Delegate pipeline )
    {
        ArgumentNullException.ThrowIfNull( pipeline );
        return StepNode.ToSteps( StepNode.Of( pipeline ) );
    }

    private static string Describe( IReadOnlyList<PipelineStep> steps )
    {
        var text = new StringBuilder();
        Append( steps, 0 );
        return text.ToString();

        void Append( IReadOnlyList<PipelineStep> items, int depth )
        {
            foreach ( var step in items )
            {
                if ( text.Length > 0 )
                    text.Append( '\n' );

                text.Append( ' ', depth * 2 ).Append( step );
                Append( step.Steps, depth + 1 );
            }
        }
    }
}
