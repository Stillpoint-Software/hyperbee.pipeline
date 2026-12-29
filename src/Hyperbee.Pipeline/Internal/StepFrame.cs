using Hyperbee.Pipeline.Context;

namespace Hyperbee.Pipeline.Internal;

// The step that a context is running. Disposing the frame restores the name and the id of the step around it.

internal sealed class StepFrame : IDisposable
{
    private readonly IPipelineContextControl _control;
    private readonly PipelineContext _context; // null for other implementations, which do not track frames
    private readonly StepFrame _parent;
    private readonly string _outerName;
    private readonly int _outerId;
    private string _name;
    private int _disposed;

    public StepFrame( IPipelineContextControl control, IPipelineContext context )
    {
        _control = control;
        _context = context as PipelineContext;
        _parent = _context?.CurrentFrame;
        _outerName = context.Name;
        _outerId = context.Id;
    }

    // from the outermost step to this one
    public string Path => _parent == null ? _name : $"{_parent.Path} > {_name}";

    public void Enter( string name )
    {
        _name = name;

        if ( _context != null )
            _context.CurrentFrame = this;
    }

    public void Dispose()
    {
        if ( Interlocked.CompareExchange( ref _disposed, 1, 0 ) != 0 )
            return;

        _control.Id = _outerId;
        _control.Name = _outerName;

        if ( _context != null )
            _context.CurrentFrame = _parent;
    }

    // For use in an exception filter, so that nothing happens unless a step throws. The filter runs before the frame is
    // disposed, and always returns false, so the exception continues with its stack trace unchanged.
    public static bool RecordFailure( IPipelineContext context, Exception exception )
    {
        (context as PipelineContext)?.RecordFailure( exception );
        return false;
    }
}
