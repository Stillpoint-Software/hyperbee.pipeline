using Hyperbee.Pipeline.Binders;
using Hyperbee.Pipeline.Extensions.Implementation;
using Hyperbee.Pipeline.Internal;

namespace Hyperbee.Pipeline;

public static class PipeBlockBuilder
{
    public static IPipelineBuilder<TStart, TNext> Pipe<TStart, TOutput, TNext>(
        this IPipelineBuilder<TStart, TOutput> parent,
        Func<IPipelineStartBuilder<TOutput, TOutput>, IPipelineBuilder<TOutput, TNext>> builder )
    {
        return Pipe( parent, true, builder );
    }

    public static IPipelineBuilder<TStart, TNext> Pipe<TStart, TOutput, TNext>(
        this IPipelineBuilder<TStart, TOutput> parent,
        bool inheritMiddleware,
        Func<IPipelineStartBuilder<TOutput, TOutput>, IPipelineBuilder<TOutput, TNext>> builder )
    {
        ArgumentNullException.ThrowIfNull( builder );

        var (parentFunction, parentMiddleware) = parent.GetPipelineFunction();
        var block = PipelineFactory.Start<TOutput>( inheritMiddleware ? parentMiddleware : null );
        var inner = (PipelineBuilder<TOutput, TNext>) builder( block );
        var function = inner.Function;

        return new PipelineBuilder<TStart, TNext>
        {
            Function = new PipeBlockBinder<TStart, TOutput>( parentFunction ).Bind( function ),
            Middleware = parentMiddleware,
            LastStep = new StepNode( StepNode.Of( parent ), StepKind.Pipe, null, inner: StepNode.Of( inner ) )
        };
    }
}

