using Hyperbee.Pipeline.Binders;
using Hyperbee.Pipeline.Commands;
using Hyperbee.Pipeline.Context;
using Hyperbee.Pipeline.Extensions.Implementation;
using Hyperbee.Pipeline.Internal;

namespace Hyperbee.Pipeline;

public static class CommandStatementBuilder
{
    // PipeAsync: transform value through a command's pipeline

    public static IPipelineBuilder<TStart, TNext> PipeAsync<TStart, TOutput, TNext>(
        this IPipelineBuilder<TStart, TOutput> parent,
        ICommandFunction<TOutput, TNext> command,
        string name
    )
    {
        return PipeStatementBuilder<TStart, TOutput>.PipeAsync( parent, command.PipelineFunction, null, name ?? StepName.From( command.GetType() ) );
    }

    public static IPipelineBuilder<TStart, TNext> PipeAsync<TStart, TOutput, TNext>(
        this IPipelineBuilder<TStart, TOutput> parent,
        ICommandFunction<TOutput, TNext> command,
        Action<IPipelineContext> config = null
    )
    {
        return PipeStatementBuilder<TStart, TOutput>.PipeAsync( parent, command.PipelineFunction, config, StepName.From( command.GetType() ) );
    }

    // CallAsync: run a command's pipeline for side effects, preserve input

    public static IPipelineBuilder<TStart, TOutput> CallAsync<TStart, TOutput>(
        this IPipelineBuilder<TStart, TOutput> parent,
        ICommandProcedure<TOutput> command,
        string name
    )
    {
        return CallStatementBuilder<TStart, TOutput>.CallAsync( parent, command.PipelineFunction, null, name ?? StepName.From( command.GetType() ) );
    }

    public static IPipelineBuilder<TStart, TOutput> CallAsync<TStart, TOutput>(
        this IPipelineBuilder<TStart, TOutput> parent,
        ICommandProcedure<TOutput> command,
        Action<IPipelineContext> config = null
    )
    {
        return CallStatementBuilder<TStart, TOutput>.CallAsync( parent, command.PipelineFunction, config, StepName.From( command.GetType() ) );
    }

    // PipeIf: conditionally transform value through a command's pipeline

    public static IPipelineBuilder<TStart, TNext> PipeIf<TStart, TOutput, TNext>(
        this IPipelineBuilder<TStart, TOutput> parent,
        Function<TOutput, bool> condition,
        ICommandFunction<TOutput, TNext> command
    )
    {
        ArgumentNullException.ThrowIfNull( command );
        ArgumentNullException.ThrowIfNull( condition );

        var (parentFunction, parentMiddleware) = parent.GetPipelineFunction();

        return new PipelineBuilder<TStart, TNext>
        {
            Function = new PipeIfBlockBinder<TStart, TOutput>( condition, parentFunction )
                .Bind( command.PipelineFunction ),
            Middleware = parentMiddleware,
            LastStep = new StepNode( StepNode.Of( parent ), StepKind.PipeIf, StepName.From( command.GetType() ), inner: StepNode.Of( command.PipelineFunction ) )
        };
    }

    // CallIf: conditionally run a command's pipeline for side effects, preserve input

    public static IPipelineBuilder<TStart, TOutput> CallIf<TStart, TOutput>(
        this IPipelineBuilder<TStart, TOutput> parent,
        Function<TOutput, bool> condition,
        ICommandProcedure<TOutput> command
    )
    {
        ArgumentNullException.ThrowIfNull( command );
        ArgumentNullException.ThrowIfNull( condition );

        var (parentFunction, parentMiddleware) = parent.GetPipelineFunction();

        FunctionAsync<TOutput, object> wrappedFunction = async ( context, argument ) =>
        {
            await command.PipelineFunction( context, argument ).ConfigureAwait( false );
            return null;
        };

        return new PipelineBuilder<TStart, TOutput>
        {
            Function = new CallIfBlockBinder<TStart, TOutput>( condition, parentFunction )
                .Bind( wrappedFunction ),
            Middleware = parentMiddleware,
            LastStep = new StepNode( StepNode.Of( parent ), StepKind.CallIf, StepName.From( command.GetType() ), inner: StepNode.Of( command.PipelineFunction ) )
        };
    }

    // PipeAsync with selector: map TOutput -> TInput before running command

    public static IPipelineBuilder<TStart, TNext> PipeAsync<TStart, TOutput, TInput, TNext>(
        this IPipelineBuilder<TStart, TOutput> parent,
        ICommandFunction<TInput, TNext> command,
        Function<TOutput, TInput> selector,
        Action<IPipelineContext> config = null
    )
    {
        ArgumentNullException.ThrowIfNull( command );
        ArgumentNullException.ThrowIfNull( selector );

        var selected = PipeStatementBuilder<TStart, TOutput>.Pipe( parent, selector, name: nameof( selector ) );
        return selected.PipeAsync( command, config );
    }

    // CallAsync with selector: map TOutput -> TInput before running procedure, preserve TOutput

    public static IPipelineBuilder<TStart, TOutput> CallAsync<TStart, TOutput, TInput>(
        this IPipelineBuilder<TStart, TOutput> parent,
        ICommandProcedure<TInput> command,
        Function<TOutput, TInput> selector,
        Action<IPipelineContext> config = null
    )
    {
        ArgumentNullException.ThrowIfNull( command );
        ArgumentNullException.ThrowIfNull( selector );

        ProcedureAsync<TOutput> adapted = async ( context, argument ) =>
            await command.PipelineFunction( context, selector( context, argument ) ).ConfigureAwait( false );

        return CallStatementBuilder<TStart, TOutput>.CallAsync( parent, adapted, config, StepName.From( command.GetType() ), inner: StepNode.Of( command.PipelineFunction ) );
    }
}
