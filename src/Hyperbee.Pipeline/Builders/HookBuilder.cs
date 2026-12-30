using Hyperbee.Pipeline.Binders;
using Hyperbee.Pipeline.Extensions.Implementation;
using Hyperbee.Pipeline.Internal;

namespace Hyperbee.Pipeline;

public static class HookBuilder
{
    /// <summary>
    /// Adds middleware that surrounds each step, one at a time. Hooks go right after <c>Start</c>, and the last one is the outermost.
    /// </summary>
    /// <remarks>
    /// To reuse a hook, write an extension method on <see cref="IPipelineStartBuilder{TStart, TOutput}"/> that calls this one.
    /// </remarks>
    public static IPipelineStartBuilder<TStart, TOutput> HookAsync<TStart, TOutput>(
        this IPipelineStartBuilder<TStart, TOutput> parent,
        MiddlewareAsync<object, object> functionMiddleware
    )
    {
        return HookBuilder<TStart, TOutput>.HookAsync( parent, functionMiddleware );
    }

    /// <summary>
    /// Adds middleware that surrounds each step, one at a time. Hooks go right after <c>Start</c>, and the last one is the outermost.
    /// </summary>
    /// <remarks>
    /// To reuse a hook, write an extension method on <see cref="IPipelineStartBuilder{TStart, TOutput}"/> that calls this one.
    /// </remarks>
    public static IPipelineStartBuilder<TStart, TOutput> HookAsync<TStart, TOutput>(
        this IPipelineStartBuilder<TStart, TOutput> parent,
        IEnumerable<MiddlewareAsync<object, object>> functionMiddleware
    )
    {
        return HookBuilder<TStart, TOutput>.HookAsync( parent, functionMiddleware );
    }
}

internal static class HookBuilder<TStart, TOutput>
{
    public static IPipelineStartBuilder<TStart, TOutput> HookAsync(
        IPipelineStartBuilder<TStart, TOutput> parent,
        MiddlewareAsync<object, object> functionMiddleware
    )
    {
        if ( functionMiddleware == null )
            return parent;

        var (parentFunction, parentMiddleware) = parent.GetPipelineFunction();

        return new PipelineBuilder<TStart, TOutput>
        {
            Function = parentFunction,
            Middleware = new HookBinder<object, object>( parentMiddleware ).Bind( functionMiddleware ),
            LastStep = new StepNode( StepNode.Of( parent ), StepKind.Hook, StepName.From( functionMiddleware ) )
        };
    }

    public static IPipelineStartBuilder<TStart, TOutput> HookAsync(
        IPipelineStartBuilder<TStart, TOutput> parent,
        IEnumerable<MiddlewareAsync<object, object>> functionMiddleware
    )
    {
        if ( functionMiddleware == null )
            return parent;

        var builder = parent;

        foreach ( var middleware in functionMiddleware )
        {
            builder = HookAsync( builder, middleware );
        }

        return builder;
    }
}
