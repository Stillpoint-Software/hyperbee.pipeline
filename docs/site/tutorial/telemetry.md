---
title: "6. Add Telemetry"
description: "Part 6 of the tutorial: record a trace and a duration metric for every command with one wrap and OpenTelemetry."
parent: "Tutorial: Order Service"
nav_order: 6
---

# 6. Add Telemetry

In this part you record a span and a duration for every command. The library has no telemetry of its own, and needs none:
one wrap in `DefaultProfile` covers every command that uses it.

## Add the Packages

```bash
dotnet add package OpenTelemetry.Extensions.Hosting
dotnet add package OpenTelemetry.Instrumentation.AspNetCore
dotnet add package OpenTelemetry.Exporter.Console
```

The console exporter is for this tutorial. In production you would export to a collector.

## Write the Middleware

.NET has tracing and metrics types built in, so the middleware depends only on `System.Diagnostics`:

```csharp title="Pipelines/TelemetryMiddleware.cs"
using System.Diagnostics;
using System.Diagnostics.Metrics;
using Hyperbee.Pipeline;
using Hyperbee.Pipeline.Context;
using Hyperbee.Pipeline.Validation;

namespace OrderService.Pipelines;

public static class TelemetryMiddleware
{
    public const string SourceName = "OrderService.Pipelines";

    private static readonly ActivitySource Source = new( SourceName );
    private static readonly Meter Meter = new( SourceName );

    private static readonly Histogram<double> Duration =
        Meter.CreateHistogram<double>( "pipeline.duration", "s", "Duration of a pipeline run." );

    public static IPipelineBuilder<TStart, TOutput> WithTelemetry<TStart, TOutput>(
        this IPipelineBuilder<TStart, TOutput> builder )
    {
        var operation = typeof( TStart ).Name;

        return builder.WrapAsync( async ( context, argument, next ) =>
        {
            using var activity = Source.StartActivity( operation );

            var started = Stopwatch.GetTimestamp();
            var outcome = "error";

            try
            {
                var result = await next( context, argument );
                outcome = GetOutcome( context );

                if ( context.IsError )
                    activity?.SetStatus( ActivityStatusCode.Error, context.Exception.Message );

                return result;
            }
            catch ( Exception exception )
            {
                activity?.SetStatus( ActivityStatusCode.Error, exception.Message );
                throw;
            }
            finally
            {
                activity?.SetTag( "pipeline.outcome", outcome );

                Duration.Record(
                    Stopwatch.GetElapsedTime( started ).TotalSeconds,
                    new KeyValuePair<string, object?>( "pipeline.operation", operation ),
                    new KeyValuePair<string, object?>( "pipeline.outcome", outcome ) );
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

The middleware looks for failures in two places. An exception from one of the command's own steps passes through the wrap.
Everything else, such as a validation failure or an error in a composed command, is recorded on the context.

The operation is named after the input type. This is why `GetOrder` is a type of its own and not a `Guid`.

## Add It to the Profile

Override `OnBuild` in `DefaultProfile`:

```csharp title="Pipelines/Profiles.cs" ins={14-17}
using Hyperbee.Pipeline;
using Hyperbee.Pipeline.Auth;
using OrderService.Security;

namespace OrderService.Pipelines;

public class DefaultProfile : PipelineProfile
{
    public override IPipelineStartBuilder<TStart, TStart> OnStart<TStart>( IPipelineStartBuilder<TStart, TStart> builder )
    {
        return builder.WithStepLogging();
    }

    public override IPipelineBuilder<TStart, TOutput> OnBuild<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder )
    {
        return builder.WithTelemetry();
    }
}

public class ReadOrdersProfile : PipelineProfile
{
    public override IPipelineBuilder<TStart, TOutput> OnAuthorize<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder )
    {
        return builder.RequireAuth( ( ctx, request, user ) => user.HasPermission( Permissions.ReadOrders ) );
    }
}

public class WriteOrdersProfile : PipelineProfile
{
    public override IPipelineBuilder<TStart, TOutput> OnAuthorize<TStart, TOutput>( IPipelineBuilder<TStart, TOutput> builder )
    {
        return builder.RequireAuth( ( ctx, request, user ) => user.HasPermission( Permissions.WriteOrders ) );
    }
}
```

No command changes.

## Collect the Telemetry

OpenTelemetry ignores sources that it was not told about, so add yours by name:

```csharp title="Program.cs" ins={8-9,28-37}
using Hyperbee.Pipeline;
using Hyperbee.Pipeline.AspNetCore.Extensions;
using Hyperbee.Pipeline.Auth;
using Hyperbee.Pipeline.Validation;
using Hyperbee.Pipeline.Validation.FluentValidation;
using OrderService.Orders;
using OrderService.Pipelines;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

var builder = WebApplication.CreateBuilder( args );

builder.Services.AddSingleton<IOrderStore, InMemoryOrderStore>();

builder.Services.AddAuthentication().AddJwtBearer();
builder.Services.AddHttpContextAccessor();
builder.Services.AddClaimPrincipalAccessor();

builder.Services.AddPipeline( includeAllServices: true );
builder.Services.AddOrderPipelines();
builder.Services.AddPipelineCommands();
builder.Services.AddPipelineValidation( config => config
    .UseFluentValidation( options => options
        .ScanAssembly( typeof( PlaceOrderValidator ).Assembly, ServiceLifetime.Singleton )
    )
);

builder.Services.AddOpenTelemetry()
    .WithTracing( tracing => tracing
        .AddAspNetCoreInstrumentation()
        .AddSource( TelemetryMiddleware.SourceName )
        .AddConsoleExporter()
    )
    .WithMetrics( metrics => metrics
        .AddMeter( TelemetryMiddleware.SourceName )
        .AddConsoleExporter()
    );

var app = builder.Build();

app.UseAuthentication();

app.MapPost( "/orders", async ( PlaceOrder request, IPlaceOrderCommand command, CancellationToken cancellation ) =>
{
    var result = await command.ExecuteAsync( request, cancellation );
    return result.ToResult( order => Results.Created( $"/orders/{order.Id}", order ) );
} );

app.MapGet( "/orders/{id:guid}", async ( Guid id, IGetOrderCommand command, CancellationToken cancellation ) =>
{
    var result = await command.ExecuteAsync( new GetOrder( id ), cancellation );
    return result.ToResult();
} );

app.Run();
```

## Run It

Place an order as the writer. The console shows a span for the request, and a span for the command inside it:

```text
Activity.DisplayName:        PlaceOrder
Activity.Kind:               Internal
Activity.Tags:
    pipeline.outcome: success
```

Send an invalid order, and the outcome is `invalid`. The `pipeline.duration` metric is exported once a minute, with the same
outcome as a tag.

Place an order as the reader, and there is only the span for the request. The claims check runs before the wraps, so a denied
call is never recorded as a run. [Audit denied calls](../security/hardening.html#audit-denied-calls) shows how to record
those too.

## Next

[Part 7](testing.html) tests the commands, with their middleware.

To read more, see [Telemetry](../telemetry.html).
