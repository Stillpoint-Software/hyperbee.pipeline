using Hyperbee.Pipeline.Context;
using Microsoft.Extensions.Logging;

namespace Hyperbee.Pipeline.Commands;

public abstract class CommandFunction<TStart, TOutput> : ICommandFunction<TStart, TOutput>
{
    private IPipelineContextFactory ContextFactory { get; }
    protected Lazy<FunctionAsync<TStart, TOutput>> Pipeline { get; }

    // for the debugger; it does not build the pipeline
    private IReadOnlyList<PipelineStep> PipelineSteps => Pipeline.IsValueCreated ? Pipeline.Value.GetSteps() : null;

    protected ILogger Logger { get; }

    protected CommandFunction( IPipelineContextFactory pipelineContextFactory, ILogger logger )
    {
        ContextFactory = pipelineContextFactory;
        Pipeline = new Lazy<FunctionAsync<TStart, TOutput>>( CreatePipeline );
        Logger = logger;
    }

    protected abstract FunctionAsync<TStart, TOutput> CreatePipeline();

    FunctionAsync<TStart, TOutput> ICommandFunction<TStart, TOutput>.PipelineFunction => Pipeline.Value;

    public virtual Task<CommandResult<TOutput>> ExecuteAsync( CancellationToken cancellation = default ) => ExecuteAsync( default, cancellation );

    public virtual async Task<CommandResult<TOutput>> ExecuteAsync( TStart argument, CancellationToken cancellation = default )
    {
        var context = ContextFactory.Create( Logger, cancellation );

        return new CommandResult<TOutput>
        {
            Result = await Pipeline.Value( context, argument ).ConfigureAwait( false ),
            Context = context,
            CommandType = GetType()
        };
    }
}

public abstract class CommandFunction<TOutput> : ICommandFunction<TOutput>
{
    private IPipelineContextFactory ContextFactory { get; }
    protected Lazy<FunctionAsync<Arg.Empty, TOutput>> Pipeline { get; }

    // for the debugger; it does not build the pipeline
    private IReadOnlyList<PipelineStep> PipelineSteps => Pipeline.IsValueCreated ? Pipeline.Value.GetSteps() : null;

    protected ILogger Logger { get; }

    protected CommandFunction( IPipelineContextFactory pipelineContextFactory, ILogger logger )
    {
        ContextFactory = pipelineContextFactory;
        Pipeline = new Lazy<FunctionAsync<Arg.Empty, TOutput>>( CreatePipeline );
        Logger = logger;
    }

    protected abstract FunctionAsync<Arg.Empty, TOutput> CreatePipeline();

    FunctionAsync<Arg.Empty, TOutput> ICommandFunction<TOutput>.PipelineFunction => Pipeline.Value;

    public virtual async Task<CommandResult<TOutput>> ExecuteAsync( CancellationToken cancellation = default )
    {
        var context = ContextFactory.Create( Logger, cancellation );

        return new CommandResult<TOutput>
        {
            Result = await Pipeline.Value( context ).ConfigureAwait( false ),
            Context = context,
            CommandType = GetType()
        };
    }
}
