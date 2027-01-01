using System.ComponentModel;
using System.Runtime.CompilerServices;
using Hyperbee.Pipeline.Binders;
using Hyperbee.Pipeline.Context;
using Hyperbee.Pipeline.Extensions.Implementation;
using Hyperbee.Pipeline.Internal;

namespace Hyperbee.Pipeline;

public static class PipeStatementBuilder
{
    /// <summary>
    /// Adds a step that replaces the value with the result of <paramref name="next"/>.
    /// </summary>
    /// <remarks>
    /// Give each step one job, and name its method for that job. A step that loads, decides, and saves is three steps.
    /// Put logging, retries, and transactions in <c>HookAsync</c> or <c>WrapAsync</c>.
    /// See <see href="https://stillpoint-software.github.io/hyperbee.pipeline/syntax/designing-steps.html">Designing Steps</see>.
    /// </remarks>
    public static IPipelineBuilder<TStart, TNext> Pipe<TStart, TOutput, TNext>(
        this IPipelineBuilder<TStart, TOutput> parent,
        Function<TOutput, TNext> next,
        string name,
        [CallerFilePath] string file = null,
        [CallerLineNumber] int line = 0
    )
    {
        return PipeStatementBuilder<TStart, TOutput>.Pipe( parent, next, null, name, null, file, line );
    }

    /// <summary>
    /// Adds a step that replaces the value with the result of <paramref name="next"/>.
    /// </summary>
    /// <remarks>
    /// Give each step one job, and name its method for that job. A step that loads, decides, and saves is three steps.
    /// Put logging, retries, and transactions in <c>HookAsync</c> or <c>WrapAsync</c>.
    /// See <see href="https://stillpoint-software.github.io/hyperbee.pipeline/syntax/designing-steps.html">Designing Steps</see>.
    /// </remarks>
    public static IPipelineBuilder<TStart, TNext> Pipe<TStart, TOutput, TNext>(
        this IPipelineBuilder<TStart, TOutput> parent,
        Function<TOutput, TNext> next,
        Action<IPipelineContext> config = null,
        [CallerArgumentExpression( nameof( next ) )] string expression = null,
        [CallerFilePath] string file = null,
        [CallerLineNumber] int line = 0
    )
    {
        return PipeStatementBuilder<TStart, TOutput>.Pipe( parent, next, config, null, expression, file, line );
    }

    /// <summary>
    /// Adds an asynchronous step that replaces the value with the result of <paramref name="next"/>.
    /// </summary>
    /// <remarks>
    /// Give each step one job, and name its method for that job. A step that loads, decides, and saves is three steps.
    /// Put logging, retries, and transactions in <c>HookAsync</c> or <c>WrapAsync</c>.
    /// See <see href="https://stillpoint-software.github.io/hyperbee.pipeline/syntax/designing-steps.html">Designing Steps</see>.
    /// </remarks>
    public static IPipelineBuilder<TStart, TNext> PipeAsync<TStart, TOutput, TNext>(
        this IPipelineBuilder<TStart, TOutput> parent,
        FunctionAsync<TOutput, TNext> next,
        string name,
        [CallerFilePath] string file = null,
        [CallerLineNumber] int line = 0
    )
    {
        return PipeStatementBuilder<TStart, TOutput>.PipeAsync( parent, next, null, name, null, file, line );
    }

    /// <summary>
    /// Adds an asynchronous step that replaces the value with the result of <paramref name="next"/>.
    /// </summary>
    /// <remarks>
    /// Give each step one job, and name its method for that job. A step that loads, decides, and saves is three steps.
    /// Put logging, retries, and transactions in <c>HookAsync</c> or <c>WrapAsync</c>.
    /// See <see href="https://stillpoint-software.github.io/hyperbee.pipeline/syntax/designing-steps.html">Designing Steps</see>.
    /// </remarks>
    public static IPipelineBuilder<TStart, TNext> PipeAsync<TStart, TOutput, TNext>(
        this IPipelineBuilder<TStart, TOutput> parent,
        FunctionAsync<TOutput, TNext> next,
        Action<IPipelineContext> config = null,
        [CallerArgumentExpression( nameof( next ) )] string expression = null,
        [CallerFilePath] string file = null,
        [CallerLineNumber] int line = 0
    )
    {
        return PipeStatementBuilder<TStart, TOutput>.PipeAsync( parent, next, config, null, expression, file, line );
    }

    // The signatures without caller information, for assemblies that were compiled against them. A compiler that does not
    // know OverloadResolutionPriority, before C# 13, also picks them when a name or a configure action is given.

    [EditorBrowsable( EditorBrowsableState.Never )]
    [OverloadResolutionPriority( -1 )]
    public static IPipelineBuilder<TStart, TNext> Pipe<TStart, TOutput, TNext>(
        this IPipelineBuilder<TStart, TOutput> parent,
        Function<TOutput, TNext> next,
        string name
    )
    {
        return PipeStatementBuilder<TStart, TOutput>.Pipe( parent, next, null, name );
    }

    [EditorBrowsable( EditorBrowsableState.Never )]
    [OverloadResolutionPriority( -1 )]
    public static IPipelineBuilder<TStart, TNext> Pipe<TStart, TOutput, TNext>(
        this IPipelineBuilder<TStart, TOutput> parent,
        Function<TOutput, TNext> next,
        Action<IPipelineContext> config
    )
    {
        return PipeStatementBuilder<TStart, TOutput>.Pipe( parent, next, config );
    }

    [EditorBrowsable( EditorBrowsableState.Never )]
    [OverloadResolutionPriority( -1 )]
    public static IPipelineBuilder<TStart, TNext> PipeAsync<TStart, TOutput, TNext>(
        this IPipelineBuilder<TStart, TOutput> parent,
        FunctionAsync<TOutput, TNext> next,
        string name
    )
    {
        return PipeStatementBuilder<TStart, TOutput>.PipeAsync( parent, next, null, name );
    }

    [EditorBrowsable( EditorBrowsableState.Never )]
    [OverloadResolutionPriority( -1 )]
    public static IPipelineBuilder<TStart, TNext> PipeAsync<TStart, TOutput, TNext>(
        this IPipelineBuilder<TStart, TOutput> parent,
        FunctionAsync<TOutput, TNext> next,
        Action<IPipelineContext> config
    )
    {
        return PipeStatementBuilder<TStart, TOutput>.PipeAsync( parent, next, config );
    }
}

internal static class PipeStatementBuilder<TStart, TOutput>
{
    public static IPipelineBuilder<TStart, TNext> Pipe<TNext>(
        IPipelineBuilder<TStart, TOutput> parent,
        Function<TOutput, TNext> next,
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

        return new PipelineBuilder<TStart, TNext>
        {
            Function = new PipeStatementBinder<TStart, TOutput>( parentFunction, parentMiddleware, config ).Bind( AsyncNext, name ),
            Middleware = parentMiddleware,
            LastStep = new StepNode( StepNode.Of( parent ), StepKind.Pipe, name, file, line, StepNode.Of( next ) )
        };

        // task wrapper

        Task<TNext> AsyncNext( IPipelineContext context, TOutput argument )
        {
            return Task.FromResult( next( context, argument ) );
        }
    }

    public static IPipelineBuilder<TStart, TNext> PipeAsync<TNext>(
        IPipelineBuilder<TStart, TOutput> parent,
        FunctionAsync<TOutput, TNext> next,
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

        return new PipelineBuilder<TStart, TNext>
        {
            Function = new PipeStatementBinder<TStart, TOutput>( parentFunction, parentMiddleware, config ).Bind( next, name ),
            Middleware = parentMiddleware,
            LastStep = new StepNode( StepNode.Of( parent ), StepKind.Pipe, name, file, line, StepNode.Of( next ) )
        };
    }
}
