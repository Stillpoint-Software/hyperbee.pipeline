using Hyperbee.Pipeline.Binders;
using Hyperbee.Pipeline.Extensions.Implementation;
using Hyperbee.Pipeline.Internal;

namespace Hyperbee.Pipeline;

public static class ForEachBlockBuilder
{
    public static ForEachBlockBuilderWrapper<TStart, TOutput> ForEach<TStart, TOutput>( this IPipelineBuilder<TStart, TOutput> parent )
    {
        return new ForEachBlockBuilderWrapper<TStart, TOutput>( parent );
    }

    public class ForEachBlockBuilderWrapper<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> parent )
    {
        public IPipelineBuilder<TStart, TOutput> Type<TElement>( Func<IPipelineStartBuilder<TElement, TElement>, IPipelineBuilder> builder )
        {
            return Type<TElement>( true, builder );
        }

        public IPipelineBuilder<TStart, TOutput> Type<TElement>( bool inheritMiddleware, Func<IPipelineStartBuilder<TElement, TElement>, IPipelineBuilder> builder )
        {
            ArgumentNullException.ThrowIfNull( builder );

            var (parentFunction, parentMiddleware) = parent.GetPipelineFunction();
            var block = PipelineFactory.Start<TElement>( inheritMiddleware ? parentMiddleware : null );
            var inner = builder( block );
            var function = inner.CastFunction<TElement, object>();
            var middleware = (inner as IPipelineFunctionProvider<TElement, object>)?.GetPipelineFunction().Middleware;

            return new PipelineBuilder<TStart, TOutput>
            {
                Function = new ForEachBlockBinder<TStart, TOutput, TElement>( parentFunction ).Bind( function ),
                Middleware = parentMiddleware,
                LastStep = new StepNode( StepNode.Of( parent ), StepKind.ForEach, StepName.From( typeof( TElement ) ), inner: StepNode.Of( inner ) )
            };
        }
    }
}



