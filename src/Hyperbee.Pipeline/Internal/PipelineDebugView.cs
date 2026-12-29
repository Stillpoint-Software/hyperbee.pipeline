using System.Diagnostics;
using System.Reflection;
using Hyperbee.Pipeline;
using Hyperbee.Pipeline.Internal;

[assembly: DebuggerTypeProxy( typeof( PipelineDebugView ), Target = typeof( FunctionAsync<,> ) )]
[assembly: DebuggerTypeProxy( typeof( PipelineDebugView ), Target = typeof( ProcedureAsync<> ) )]

namespace Hyperbee.Pipeline.Internal;

// What a debugger shows when a pipeline delegate is expanded: its steps, before the usual members of a delegate.

internal sealed class PipelineDebugView( Delegate pipeline )
{
    public PipelineStep[] Steps => StepNode.ToSteps( StepNode.Of( pipeline ) ).ToArray();
    public MethodInfo Method => pipeline.Method;
    public object Target => pipeline.Target;
}
