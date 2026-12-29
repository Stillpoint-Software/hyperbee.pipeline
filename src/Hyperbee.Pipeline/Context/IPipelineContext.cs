using Microsoft.Extensions.Logging;

namespace Hyperbee.Pipeline.Context;

public interface IPipelineContext
{
    CancellationToken CancellationToken { get; }

    ContextItems Items { get; }
    IServiceProvider ServiceProvider { get; init; }

    Exception Exception { get; set; }

    /// <summary>
    /// Where the exception came from: the names of the steps from the outermost to the one that failed, such as
    /// <c>PriceCommand &gt; LoadPriceAsync</c>. <c>null</c> if there is no exception, or if it was not thrown by a step.
    /// </summary>
    string FailedStep => null;

    bool Throws { get; }
    bool HaltOnError { get; }

    bool Success { get; }
    bool IsError { get; }
    bool IsCanceled { get; }

    object CancellationValue { get; }
    bool HasCancellationValue { get; }

    void CancelAfter();
    void CancelAfter( object cancellationValue );
    void ThrowIfError();
    IPipelineContext Clone( bool throws );

    string Name { get; set; }
    int Id { get; }

    ILogger Logger { get; }
}
