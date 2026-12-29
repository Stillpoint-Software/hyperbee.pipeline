using Hyperbee.Pipeline.Context;
using Hyperbee.Pipeline.Internal;

namespace Hyperbee.Pipeline.Extensions.Implementation;

public static class ContextImplExtensions
{
    public static bool HandleCancellationRequested<TOutput>( this IPipelineContextControl control, TOutput value )
    {
        if ( !control.CancellationToken.IsCancellationRequested )
            return false;

        if ( !control.HasCancellationValue )
            control.CancellationValue = value;

        return true;
    }

    public static IDisposable CreateFrame( this IPipelineContextControl control, IPipelineContext context, Action<IPipelineContext> configure, string defaultName = null )
    {
        var frame = new StepFrame( control, context );

        try
        {
            control.Id = control.GetNextId();
            control.Name = defaultName;

            configure?.Invoke( context ); // invoke user configure

            frame.Enter( context.Name );
            return frame;
        }
        catch
        {
            frame.Dispose();
            throw;
        }
    }
}
