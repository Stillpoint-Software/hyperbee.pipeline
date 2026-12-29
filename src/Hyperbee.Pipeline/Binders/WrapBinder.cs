using Hyperbee.Pipeline.Context;
using Hyperbee.Pipeline.Extensions.Implementation;
using Hyperbee.Pipeline.Internal;

namespace Hyperbee.Pipeline.Binders;

internal class WrapBinder<TStart, TOutput>
{
    private MiddlewareAsync<TStart, TOutput> Middleware { get; }
    private Action<IPipelineContext> Configure { get; }
    private string Name { get; }

    public WrapBinder( MiddlewareAsync<TStart, TOutput> middleware, Action<IPipelineContext> configure, string name )
    {
        Middleware = middleware;
        Configure = configure;
        Name = name;
    }

    public FunctionAsync<TStart, TOutput> Bind( FunctionAsync<TStart, TOutput> next )
    {
        return async ( context, argument ) =>
        {
            var contextControl = (IPipelineContextControl) context;

            using var _ = contextControl.CreateFrame( context, Configure, Name );

            try
            {
                return await Middleware(
                    context,
                    argument,
                    async ( context1, argument1 ) => await next( context1, argument1 ).ConfigureAwait( false )
                ).ConfigureAwait( false );
            }
            catch ( Exception ex ) when ( StepFrame.RecordFailure( context, ex ) )
            {
                throw;
            }
        };
    }
}
