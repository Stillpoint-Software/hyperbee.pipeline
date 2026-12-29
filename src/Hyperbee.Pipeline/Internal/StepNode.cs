namespace Hyperbee.Pipeline.Internal;

// The steps of a builder, as a list linked from the last step to the first.
//
// Adding a step allocates one node, however long the pipeline is. That matters because commands are transient by
// default, so pipelines are built often. The public PipelineStep objects are created only when someone asks for them.

internal interface IStepSource
{
    StepNode LastStep { get; }
}

internal enum StepKind
{
    Pipe,
    PipeIf,
    Call,
    CallIf,
    ForEach,
    Reduce,
    WaitAll,
    Hook,
    Wrap
}

// inner: the last node of the steps inside this one, or an array with the last node of each branch
internal sealed class StepNode( StepNode previous, StepKind kind, string name, string file = null, int line = 0, object inner = null )
{
    // the steps that the builder, or the pipeline that the delegate runs, was made of
    public static StepNode Of( object builder ) => (builder as IStepSource)?.LastStep;
    public static StepNode Of( Delegate pipeline ) => (pipeline?.Target as IStepSource)?.LastStep;

    public static IReadOnlyList<PipelineStep> ToSteps( StepNode last )
    {
        if ( last == null )
            return [];

        var steps = new List<PipelineStep>();

        for ( var node = last; node != null; node = node.Previous )
            steps.Add( node.ToStep() );

        steps.Reverse();
        return steps;
    }

    private StepNode Previous => previous;

    private PipelineStep ToStep()
    {
        var steps = inner is StepNode[] branches
            ? branches.Select( branch => new PipelineStep( "Branch", null, null, ToSteps( branch ) ) ).ToArray()
            : ToSteps( (StepNode) inner );

        // the path is that of the machine that compiled the caller, so it can use either separator
        var location = string.IsNullOrEmpty( file ) ? null : $"{file[(file.LastIndexOfAny( ['/', '\\'] ) + 1)..]}:{line}";

        return new PipelineStep( kind.ToString(), name, location, steps );
    }
}
