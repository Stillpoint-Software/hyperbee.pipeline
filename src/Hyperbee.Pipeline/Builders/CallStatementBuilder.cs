using System.ComponentModel;
using System.Runtime.CompilerServices;
using Hyperbee.Pipeline.Binders;
using Hyperbee.Pipeline.Context;
using Hyperbee.Pipeline.Extensions.Implementation;
using Hyperbee.Pipeline.Internal;

namespace Hyperbee.Pipeline;

public static class CallStatementBuilder
{
    /// <summary>
    /// Adds a step that runs <paramref name="next"/> for its side effect, and keeps the value.
    /// </summary>
    /// <remarks>
    /// Use <c>CallAsync</c> for asynchronous work. The pipeline does not wait for an <c>async</c> lambda that is passed to <c>Call</c>.
    /// See <see href="https://stillpoint-software.github.io/hyperbee.pipeline/syntax/designing-steps.html">Designing Steps</see>.
    /// </remarks>
    public static IPipelineBuilder<TStart, TOutput> Call<TStart, TOutput>(
        this IPipelineBuilder<TStart, TOutput> parent,
        Procedure<TOutput> next,
        string name,
        [CallerFilePath] string file = null,
        [CallerLineNumber] int line = 0
    )
    {
        return CallStatementBuilder<TStart, TOutput>.Call( parent, next, null, name, null, file, line );
    }

    /// <summary>
    /// Adds a step that runs <paramref name="next"/> for its side effect, and keeps the value.
    /// </summary>
    /// <remarks>
    /// Use <c>CallAsync</c> for asynchronous work. The pipeline does not wait for an <c>async</c> lambda that is passed to <c>Call</c>.
    /// See <see href="https://stillpoint-software.github.io/hyperbee.pipeline/syntax/designing-steps.html">Designing Steps</see>.
    /// </remarks>
    public static IPipelineBuilder<TStart, TOutput> Call<TStart, TOutput>(
        this IPipelineBuilder<TStart, TOutput> parent,
        Procedure<TOutput> next,
        Action<IPipelineContext> config = null,
        [CallerArgumentExpression( nameof( next ) )] string expression = null,
        [CallerFilePath] string file = null,
        [CallerLineNumber] int line = 0
    )
    {
        return CallStatementBuilder<TStart, TOutput>.Call( parent, next, config, null, expression, file, line );
    }

    /// <summary>
    /// Adds an asynchronous step that runs <paramref name="next"/> for its side effect, such as saving or sending, and keeps the value.
    /// </summary>
    /// <remarks>
    /// See <see href="https://stillpoint-software.github.io/hyperbee.pipeline/syntax/designing-steps.html">Designing Steps</see>.
    /// </remarks>
    public static IPipelineBuilder<TStart, TOutput> CallAsync<TStart, TOutput>(
        this IPipelineBuilder<TStart, TOutput> parent,
        ProcedureAsync<TOutput> next,
        string name,
        [CallerFilePath] string file = null,
        [CallerLineNumber] int line = 0
    )
    {
        return CallStatementBuilder<TStart, TOutput>.CallAsync( parent, next, null, name, null, file, line );
    }

    /// <summary>
    /// Adds an asynchronous step that runs <paramref name="next"/> for its side effect, such as saving or sending, and keeps the value.
    /// </summary>
    /// <remarks>
    /// See <see href="https://stillpoint-software.github.io/hyperbee.pipeline/syntax/designing-steps.html">Designing Steps</see>.
    /// </remarks>
    public static IPipelineBuilder<TStart, TOutput> CallAsync<TStart, TOutput>(
        this IPipelineBuilder<TStart, TOutput> parent,
        ProcedureAsync<TOutput> next,
        Action<IPipelineContext> config = null,
        [CallerArgumentExpression( nameof( next ) )] string expression = null,
        [CallerFilePath] string file = null,
        [CallerLineNumber] int line = 0
    )
    {
        return CallStatementBuilder<TStart, TOutput>.CallAsync( parent, next, config, null, expression, file, line );
    }

    // The signatures without caller information, for assemblies that were compiled against them. A compiler that does not
    // know OverloadResolutionPriority, before C# 13, also picks them when a name or a configure action is given.

    [EditorBrowsable( EditorBrowsableState.Never )]
    [OverloadResolutionPriority( -1 )]
    public static IPipelineBuilder<TStart, TOutput> Call<TStart, TOutput>(
        this IPipelineBuilder<TStart, TOutput> parent,
        Procedure<TOutput> next,
        string name
    )
    {
        return CallStatementBuilder<TStart, TOutput>.Call( parent, next, null, name );
    }

    [EditorBrowsable( EditorBrowsableState.Never )]
    [OverloadResolutionPriority( -1 )]
    public static IPipelineBuilder<TStart, TOutput> Call<TStart, TOutput>(
        this IPipelineBuilder<TStart, TOutput> parent,
        Procedure<TOutput> next,
        Action<IPipelineContext> config
    )
    {
        return CallStatementBuilder<TStart, TOutput>.Call( parent, next, config );
    }

    [EditorBrowsable( EditorBrowsableState.Never )]
    [OverloadResolutionPriority( -1 )]
    public static IPipelineBuilder<TStart, TOutput> CallAsync<TStart, TOutput>(
        this IPipelineBuilder<TStart, TOutput> parent,
        ProcedureAsync<TOutput> next,
        string name
    )
    {
        return CallStatementBuilder<TStart, TOutput>.CallAsync( parent, next, null, name );
    }

    [EditorBrowsable( EditorBrowsableState.Never )]
    [OverloadResolutionPriority( -1 )]
    public static IPipelineBuilder<TStart, TOutput> CallAsync<TStart, TOutput>(
        this IPipelineBuilder<TStart, TOutput> parent,
        ProcedureAsync<TOutput> next,
        Action<IPipelineContext> config
    )
    {
        return CallStatementBuilder<TStart, TOutput>.CallAsync( parent, next, config );
    }
}

internal static class CallStatementBuilder<TStart, TOutput>
{
    public static IPipelineBuilder<TStart, TOutput> Call(
        IPipelineBuilder<TStart, TOutput> parent,
        Procedure<TOutput> next,
        Action<IPipelineContext> config = null,
        string name = null,
        string expression = null,
        string file = null,
        int line = 0
    )
    {
        ArgumentNullException.ThrowIfNull( next );

        name ??= StepName.From( next, expression );

        var (parentFunction, parentMiddleware) = parent.GetPipelineFunction();

        return new PipelineBuilder<TStart, TOutput>
        {
            Function = new CallStatementBinder<TStart, TOutput>( parentFunction, parentMiddleware, config ).Bind( AsyncNext, name ),
            Middleware = parentMiddleware,
            LastStep = new StepNode( StepNode.Of( parent ), StepKind.Call, name, file, line, StepNode.Of( next ) )
        };

        // task wrapper

        Task AsyncNext( IPipelineContext context, TOutput argument )
        {
            next( context, argument );
            return Task.CompletedTask;
        }
    }

    public static IPipelineBuilder<TStart, TOutput> CallAsync(
        IPipelineBuilder<TStart, TOutput> parent,
        ProcedureAsync<TOutput> next,
        Action<IPipelineContext> config = null,
        string name = null,
        string expression = null,
        string file = null,
        int line = 0,
        StepNode inner = null
    )
    {
        ArgumentNullException.ThrowIfNull( next );

        name ??= StepName.From( next, expression );

        var (parentFunction, parentMiddleware) = parent.GetPipelineFunction();

        return new PipelineBuilder<TStart, TOutput>
        {
            Function = new CallStatementBinder<TStart, TOutput>( parentFunction, parentMiddleware, config ).Bind( next, name ),
            Middleware = parentMiddleware,
            LastStep = new StepNode( StepNode.Of( parent ), StepKind.Call, name, file, line, inner ?? StepNode.Of( next ) )
        };
    }
}
