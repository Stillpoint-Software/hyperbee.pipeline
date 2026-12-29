---
title: Metrics
description: "Count and time pipeline runs with a Meter, tagged by operation and outcome, for dashboards and alerts."
parent: Telemetry
nav_order: 3
---

# Metrics

A trace explains one request. Metrics add up all of them, for dashboards and alerts.

## Record the Duration of Each Run

One histogram is enough for the three usual questions. It holds the number of runs, how long they took, and, through the outcome tag, how
many failed:

```csharp
using System.Diagnostics;
using System.Diagnostics.Metrics;
using Hyperbee.Pipeline.Validation;

public class PipelineMetrics
{
    public const string MeterName = "MyCompany.Orders";

    private readonly Histogram<double> _duration;

    public PipelineMetrics( IMeterFactory meterFactory )
    {
        var meter = meterFactory.Create( MeterName );
        _duration = meter.CreateHistogram<double>( "pipeline.duration", "s", "Duration of a pipeline run." );
    }

    public void Record( string operation, string outcome, TimeSpan elapsed )
    {
        _duration.Record(
            elapsed.TotalSeconds,
            new KeyValuePair<string, object>( "pipeline.operation", operation ),
            new KeyValuePair<string, object>( "pipeline.outcome", outcome )
        );
    }
}

public class MetricsProfile( PipelineMetrics metrics ) : PipelineProfile
{
    public override IPipelineBuilder<TStart, TOutput> OnBuild<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder )
    {
        var operation = typeof( TStart ).Name;

        return builder.WrapAsync( async ( context, argument, next ) =>
        {
            var started = Stopwatch.GetTimestamp();
            var outcome = "error"; // when a step throws

            try
            {
                var result = await next( context, argument );
                outcome = GetOutcome( context );

                return result;
            }
            finally
            {
                metrics.Record( operation, outcome, Stopwatch.GetElapsedTime( started ) );
            }
        } );
    }

    private static string GetOutcome( IPipelineContext context )
    {
        if ( context.IsError )
            return "error";

        if ( !context.IsValid() )
            return "invalid";

        return context.IsCanceled ? "canceled" : "success";
    }
}
```

`IMeterFactory` comes from the container and makes the metrics easy to test. Register the class once:

```csharp
builder.Services.AddSingleton<PipelineMetrics>();
builder.Services.AddPipelineProfile<MetricsProfile>();
```

Collect the meter by name with `AddMeter`, as shown in [Export with OpenTelemetry](../telemetry.html#export-with-opentelemetry).

## Keep Tags Few

Every combination of tag values is stored as a separate series. The operation and the outcome have a handful of values each. A user id or an
order id has millions, and belongs on a span or in a log entry.

## What to Watch

| Question | From the histogram |
| -------- | ------------------ |
| How busy is it? | The rate of the count, by operation |
| Is it slow? | The 95th percentile of the duration, by operation |
| Is it failing? | The share of the count where the outcome is `error` |
| Are clients sending bad requests? | The share where the outcome is `invalid` |

Alert on `error`, and leave `invalid` out. Rejected input is not a fault in your service, though a sudden rise can point to a broken client.

## Denied Calls

A claims check in `OnAuthorize` runs before this wrap, so denied calls are not counted. To count them, record them in an
[audit profile](../security/hardening.html#audit-denied-calls).
