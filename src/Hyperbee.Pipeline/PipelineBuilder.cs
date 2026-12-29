using Hyperbee.Pipeline.Internal;

namespace Hyperbee.Pipeline;

public class PipelineBuilder<TStart, TOutput> : PipelineFactory, IPipelineStartBuilder<TStart, TOutput>, IPipelineFunctionProvider<TStart, TOutput>, IPipelineFunction<TStart, TOutput>, IStepSource
{
    internal FunctionAsync<TStart, TOutput> Function { get; init; }
    internal MiddlewareAsync<object, object> Middleware { get; init; }

    internal StepNode LastStep { get; init; }
    StepNode IStepSource.LastStep => LastStep;

    internal PipelineBuilder()
    {
    }

    public FunctionAsync<TStart, TOutput> Build()
    {
        // build and return the outermost method
        return new BuiltPipeline<TStart, TOutput>( Function, LastStep ).InvokeAsync;
    }

    public ProcedureAsync<TStart> BuildAsProcedure()
    {
        // build and return the outermost method
        return new BuiltPipeline<TStart, TOutput>( Function, LastStep ).InvokeProcedureAsync;
    }

    FunctionAsync<TIn, TOut> IPipelineBuilder.CastFunction<TIn, TOut>()
    {
        return async ( context, argument ) =>
        {
            var result = await Function( context, Cast<TStart>( argument ) ).ConfigureAwait( false );
            return Cast<TOut>( result );
        };

        static TType Cast<TType>( object value ) => (TType) value;
    }

    // custom builders and binders need access to Function and Middleware
    IPipelineFunction<TStart, TOutput> IPipelineFunctionProvider<TStart, TOutput>.GetPipelineFunction() => this;

    FunctionAsync<TStart, TOutput> IPipelineFunction<TStart, TOutput>.Function => Function;
    MiddlewareAsync<object, object> IPipelineFunction<TStart, TOutput>.Middleware => Middleware;

    // no longer used here, but public
    public record PipelineFunction : IPipelineFunction<TStart, TOutput>
    {
        public FunctionAsync<TStart, TOutput> Function { get; init; }
        public MiddlewareAsync<object, object> Middleware { get; init; }
    }
}
