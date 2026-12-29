using Hyperbee.Pipeline.Binders.Abstractions;
using Hyperbee.Pipeline.Context;

namespace Hyperbee.Pipeline.Binders;

internal class CallStatementBinder<TStart, TOutput> : StatementBinder<TStart, TOutput>
{
    public CallStatementBinder( FunctionAsync<TStart, TOutput> function, MiddlewareAsync<object, object> middleware, Action<IPipelineContext> configure )
        : base( function, middleware, configure )
    {
    }

    public FunctionAsync<TStart, TOutput> Bind( ProcedureAsync<TOutput> next, string name )
    {
        return async ( context, argument ) =>
        {
            var (nextArgument, canceled) = await ProcessPipelineAsync( context, argument ).ConfigureAwait( false );

            if ( canceled )
                return default;

            return await ProcessStatementAsync(
                async ( ctx, arg ) =>
                {
                    await next( ctx, arg ).ConfigureAwait( false );
                    return arg;
                }, context, nextArgument, name ).ConfigureAwait( false );
        };
    }
}

