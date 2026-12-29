---
title: Telemetry
description: "Record logs, traces, and metrics for every pipeline with middleware, and export them with OpenTelemetry."
nav_order: 11
---

# Telemetry

The library does not write telemetry itself. It gives you one place to add it: middleware sees every step and every run, with its name,
its duration, and its outcome. A few lines there cover all your commands.

The examples use the types that are built into .NET: `ILogger`, `ActivitySource`, and `Meter`. They work with
[OpenTelemetry](https://opentelemetry.io/docs/languages/dotnet/) and with any other tool that listens to them.

| Signal | Answers | Middleware |
| ------ | ------- | ---------- |
| [Logs](telemetry/logging.html) | What happened in this run? | Hook for steps, wrap for runs |
| [Traces](telemetry/tracing.html) | Where did the time go? | Wrap for the run, hook for steps |
| [Metrics](telemetry/metrics.html) | How often, how long, and how many failed? | Wrap |

## Put It in a Profile

Write the middleware once, and add it to the [profile](pipeline-profiles.html) that every command uses:

```csharp
using System.Diagnostics;

public class DefaultProfile : PipelineProfile
{
    public override IPipelineBuilder<TStart, TOutput> OnBuild<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder )
    {
        return builder.WithTracing();
    }
}

public static class TracingMiddleware
{
    public const string SourceName = "MyCompany.Orders";

    private static readonly ActivitySource Source = new( SourceName );

    public static IPipelineBuilder<TStart, TOutput> WithTracing<TStart, TOutput>(
        this IPipelineBuilder<TStart, TOutput> builder )
    {
        return builder.WrapAsync( async ( context, argument, next ) =>
        {
            using var activity = Source.StartActivity( typeof( TStart ).Name );
            return await next( context, argument );
        } );
    }
}
```

## Export with OpenTelemetry

```bash
dotnet add package OpenTelemetry.Extensions.Hosting
dotnet add package OpenTelemetry.Instrumentation.AspNetCore
dotnet add package OpenTelemetry.Exporter.OpenTelemetryProtocol
```

Name your source and your meter. OpenTelemetry collects only what you list:

```csharp
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

builder.Services.AddOpenTelemetry()
    .ConfigureResource( resource => resource.AddService( "orders" ) )
    .WithTracing( tracing => tracing
        .AddAspNetCoreInstrumentation()
        .AddSource( "MyCompany.Orders" )
        .AddOtlpExporter()
    )
    .WithMetrics( metrics => metrics
        .AddAspNetCoreInstrumentation()
        .AddMeter( "MyCompany.Orders" )
        .AddOtlpExporter()
    )
    .WithLogging( logging => logging.AddOtlpExporter() );
```

The exporter sends to `http://localhost:4317`. Set the `OTEL_EXPORTER_OTLP_ENDPOINT` environment variable to change that.

## Report the Outcome Correctly

A pipeline can end in five ways, and most of them do not throw. Middleware that only catches exceptions counts the others as success. This
helper names the outcome after `next` has returned:

```csharp
using Hyperbee.Pipeline.Validation;

public static class OutcomeExtensions
{
    public static string GetOutcome( this IPipelineContext context )
    {
        if ( context.IsError )
            return "error";

        if ( !context.IsValid() )
            return "invalid";

        if ( context.CancellationValue is IStatusCodeHttpResult { StatusCode: 401 or 403 } )
            return "denied";

        return context.IsCanceled ? "canceled" : "success";
    }
}
```

An exception from one of the pipeline's own steps is not on the context yet when it passes through your wrap, so handle it in a `catch` as
well. The pages in this section show both.

## Keep Personal Data Out

Middleware receives the argument and the result of every step. Record names, durations, outcomes, and ids. Do not record whole values.

## In This Section

- [Logging](telemetry/logging.html)
- [Tracing](telemetry/tracing.html)
- [Metrics](telemetry/metrics.html)

The [tutorial](tutorial/telemetry.html) adds telemetry to a running service.
