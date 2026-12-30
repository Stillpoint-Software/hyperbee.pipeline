using Hyperbee.Pipeline.Binders;
using Hyperbee.Pipeline.Context;
using Hyperbee.Pipeline.Extensions.Implementation;
using Hyperbee.Pipeline.Internal;

namespace Hyperbee.Pipeline;

public static class WrapBuilder
{
    /// <summary>
    /// Adds middleware that surrounds all the steps before it, as one group. The last wrap is the outermost.
    /// </summary>
    /// <remarks>
    /// Use a wrap for retries, transactions, and timing. To reuse one, write an extension method on
    /// <see cref="IPipelineBuilder{TStart, TOutput}"/> that calls this one.
    /// </remarks>
    public static IPipelineBuilder<TStart, TOutput> WrapAsync<TStart, TOutput>(
        this IPipelineBuilder<TStart, TOutput> parent,
        MiddlewareAsync<TStart, TOutput> pipelineMiddleware,
        string name
    )
    {
        return WrapBuilder<TStart, TOutput>.WrapAsync( parent, pipelineMiddleware, null, name );
    }

    /// <summary>
    /// Adds middleware that surrounds all the steps before it, as one group. The last wrap is the outermost.
    /// </summary>
    /// <remarks>
    /// Use a wrap for retries, transactions, and timing. To reuse one, write an extension method on
    /// <see cref="IPipelineBuilder{TStart, TOutput}"/> that calls this one.
    /// </remarks>
    public static IPipelineBuilder<TStart, TOutput> WrapAsync<TStart, TOutput>(
        this IPipelineBuilder<TStart, TOutput> parent,
        MiddlewareAsync<TStart, TOutput> pipelineMiddleware,
        Action<IPipelineContext> config = null
    )
    {
        return WrapBuilder<TStart, TOutput>.WrapAsync( parent, pipelineMiddleware, config );
    }

    /// <summary>
    /// Adds middleware that surrounds all the steps before it, as one group. The last wrap is the outermost.
    /// </summary>
    /// <remarks>
    /// Use a wrap for retries, transactions, and timing. To reuse one, write an extension method on
    /// <see cref="IPipelineBuilder{TStart, TOutput}"/> that calls this one.
    /// </remarks>
    public static IPipelineBuilder<TStart, TOutput> WrapAsync<TStart, TOutput>(
        this IPipelineBuilder<TStart, TOutput> parent,
        IEnumerable<MiddlewareAsync<TStart, TOutput>> pipelineMiddleware,
        Action<IPipelineContext> config = null
    )
    {
        return WrapBuilder<TStart, TOutput>.WrapAsync( parent, pipelineMiddleware, config );
    }
}

internal static class WrapBuilder<TStart, TOutput>
{
    public static IPipelineBuilder<TStart, TOutput> WrapAsync(
        IPipelineBuilder<TStart, TOutput> parent,
        MiddlewareAsync<TStart, TOutput> pipelineMiddleware,
        Action<IPipelineContext> config = null,
        string name = null
    )
    {
        if ( pipelineMiddleware == null )
            return parent;

        name ??= StepName.From( pipelineMiddleware );

        var (parentFunction, parentMiddleware) = parent.GetPipelineFunction();

        return new PipelineBuilder<TStart, TOutput>
        {
            Function = new WrapBinder<TStart, TOutput>( pipelineMiddleware, config, name ).Bind( parentFunction ),
            Middleware = parentMiddleware,
            LastStep = new StepNode( null, StepKind.Wrap, name, inner: StepNode.Of( parent ) )
        };
    }

    public static IPipelineBuilder<TStart, TOutput> WrapAsync(
        IPipelineBuilder<TStart, TOutput> parent,
        IEnumerable<MiddlewareAsync<TStart, TOutput>> pipelineMiddleware,
        Action<IPipelineContext> config = null
    )
    {
        if ( pipelineMiddleware == null )
            return parent;

        var builder = parent;

        foreach ( var middleware in pipelineMiddleware )
        {
            builder = WrapAsync( builder, middleware, config );
        }

        return builder;
    }
}
