using System.Diagnostics;
using System.Runtime.ExceptionServices;
using Hyperbee.Pipeline.Internal;
using Microsoft.Extensions.Logging;

namespace Hyperbee.Pipeline.Context;

[DebuggerDisplay( "{DebuggerDisplay,nq}" )]
public class PipelineContext : IPipelineContext, IPipelineContextControl
{
    public PipelineContext()
        : this( default )
    {
    }

    public PipelineContext( CancellationToken cancellation )
    {
        CancellationSource = cancellation == default
            ? new CancellationTokenSource()
            : CancellationTokenSource.CreateLinkedTokenSource( cancellation );

        Items = new();
        _counter = new Counter();
    }

    protected PipelineContext( PipelineContext source, bool throws )
    {
        CancellationSource = CancellationTokenSource.CreateLinkedTokenSource( source.CancellationToken );

        _counter = source._counter;

        Items = source.Items;
        Logger = source.Logger;
        ServiceProvider = source.ServiceProvider;
        Throws = throws;
        HaltOnError = source.HaltOnError;
        CurrentFrame = source.CurrentFrame;
    }

    private object _cancellationValue;
    private Exception _exception;
    private Exception _failure; // the last exception that a step threw, handled or not
    private string _failurePath;
    private readonly Counter _counter;

    private sealed class Counter // create a shared counter instance to support context parallelism
    {
        private int _nextId = 1;
        public int GetNextId() => Interlocked.Increment( ref _nextId );
    }

    protected CancellationTokenSource CancellationSource { get; }
    public CancellationToken CancellationToken => CancellationSource.Token;

    object IPipelineContextControl.CancellationValue
    {
        get => CancellationValue;
        set => CancellationValue = value;
    }

    public object CancellationValue
    {
        get => _cancellationValue;
        private set
        {
            if ( HasCancellationValue )
                throw new InvalidOperationException( $"{nameof( CancellationValue )} has already been set." );

            _cancellationValue = value;
            HasCancellationValue = true;
        }
    }

    public bool HasCancellationValue { get; private set; }

    public ContextItems Items { get; }
    public IServiceProvider ServiceProvider { get; init; }

    public Exception Exception
    {
        get => _exception;
        set
        {
            _exception = value;

            if ( value != null )
                RecordFailure( value ); // a step can also record an exception without throwing it
        }
    }

    /// <inheritdoc />
    public string FailedStep => _exception == null ? null : _failurePath;

    internal StepFrame CurrentFrame { get; set; }

    public bool Throws { get; }
    public bool HaltOnError { get; init; } = true;

    public bool Success => !IsError && !IsCanceled;
    public bool IsError => Exception != null;
    public bool IsCanceled => CancellationSource.IsCancellationRequested;

    public ILogger Logger { get; init; }

    public string Name { get; set; } // set must be public to allow user to configure

    public int Id
    {
        get;
        private set;
    }

    string IPipelineContextControl.Name
    {
        get => Name;
        set => Name = value;
    }

    int IPipelineContextControl.Id
    {
        get => Id;
        set => Id = value;
    }

    public void CancelAfter() => CancellationSource.Cancel();

    public void CancelAfter( object cancellationValue )
    {
        CancellationSource.Cancel();
        CancellationValue = cancellationValue;
    }

    public void ThrowIfError()
    {
        if ( Exception != null )
            ExceptionDispatchInfo.Capture( Exception ).Throw();
    }

    public IPipelineContext Clone( bool throws = false )
    {
        return new PipelineContext( this, throws );
    }

    internal void RecordFailure( Exception exception )
    {
        // An exception passes every step on its way out, and the first one is where it came from. That also
        // applies when middleware wraps it in another exception.
        for ( var inner = exception; inner != null && _failure != null; inner = inner.InnerException )
        {
            if ( !ReferenceEquals( inner, _failure ) )
                continue;

            _failure = exception;
            return;
        }

        _failure = exception;
        _failurePath = CurrentFrame?.Path;
    }

    [DebuggerBrowsable( DebuggerBrowsableState.Never )]
    private string DebuggerDisplay
    {
        get
        {
            if ( IsError )
                return $"{Exception.GetType().Name} in {FailedStep ?? "pipeline"}: {Exception.Message}";

            var state = IsCanceled ? "Canceled" : "Success";
            return CurrentFrame == null ? state : $"{state}, running {CurrentFrame.Path} ({Id})";
        }
    }

    int IPipelineContextControl.GetNextId() => _counter.GetNextId();
}
