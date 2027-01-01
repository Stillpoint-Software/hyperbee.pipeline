---
title: "5. Share Middleware with Profiles"
description: "Part 5 of the tutorial: move logging and claims checks into pipeline profiles that commands choose by injecting a factory."
parent: "Tutorial: Order Service"
nav_order: 5
---

# 5. Share Middleware with Profiles

In this part you define the middleware for each kind of command once. A command then chooses its kind by the factory that it
injects.

## Write Logging Middleware

This hook runs around every step of a pipeline, and logs its name and duration:

```csharp title="Pipelines/LoggingMiddleware.cs"
using System.Diagnostics;
using Hyperbee.Pipeline;

namespace OrderService.Pipelines;

public static class LoggingMiddleware
{
    public static IPipelineStartBuilder<TStart, TOutput> WithStepLogging<TStart, TOutput>(
        this IPipelineStartBuilder<TStart, TOutput> builder )
    {
        return builder.HookAsync( async ( context, argument, next ) =>
        {
            var started = Stopwatch.GetTimestamp();

            try
            {
                return await next( context, argument );
            }
            finally
            {
                // "finally" also logs when the step throws.
                context.Logger?.LogInformation(
                    "Step {Step} took {Elapsed}", context.Name, Stopwatch.GetElapsedTime( started ) );
            }
        } );
    }
}
```

It logs the name of the step and not the value, because values can hold personal data.

## Define the Profiles

A profile is a named set of middleware. `OnStart` adds hooks, and `OnAuthorize` adds checks that run before anything else:

```csharp title="Pipelines/Profiles.cs"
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

## Define the Factories

A factory combines the profiles for one kind of command. Commands inject its interface:

```csharp title="Pipelines/Factories.cs"
using Hyperbee.Pipeline;

namespace OrderService.Pipelines;

public interface IReadOrdersPipelineFactory : IComposedPipelineFactory;

public interface IWriteOrdersPipelineFactory : IComposedPipelineFactory;

public class ReadOrdersPipelineFactory( ReadOrdersProfile read, DefaultProfile common )
    : ComposedPipelineFactory( read, common ), IReadOrdersPipelineFactory;

public class WriteOrdersPipelineFactory( WriteOrdersProfile write, DefaultProfile common )
    : ComposedPipelineFactory( write, common ), IWriteOrdersPipelineFactory;
```

Keep the registration next to them:

```csharp title="Pipelines/ServiceCollectionExtensions.cs"
using Hyperbee.Pipeline;

namespace OrderService.Pipelines;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddOrderPipelines( this IServiceCollection services )
    {
        services.AddPipelineProfile<DefaultProfile>();
        services.AddPipelineProfile<ReadOrdersProfile>();
        services.AddPipelineProfile<WriteOrdersProfile>();

        services.AddPipelineFactory<IReadOrdersPipelineFactory, ReadOrdersPipelineFactory>();
        services.AddPipelineFactory<IWriteOrdersPipelineFactory, WriteOrdersPipelineFactory>();

        return services;
    }
}
```

## Use the Factories

Inject the factory, and call its `Create` method in place of `Start` and `Build`. The command now holds only its own steps:

```csharp title="Orders/PlaceOrderCommand.cs" ins={5,13,20-29}
using Hyperbee.Pipeline;
using Hyperbee.Pipeline.Commands;
using Hyperbee.Pipeline.Context;
using Hyperbee.Pipeline.Validation;
using OrderService.Pipelines;

namespace OrderService.Orders;

public interface IPlaceOrderCommand : ICommandFunction<PlaceOrder, Order>;

public class PlaceOrderCommand(
    IOrderStore store,
    IWriteOrdersPipelineFactory pipelines,
    IPipelineContextFactory pipelineContextFactory,
    ILogger<PlaceOrderCommand> logger
) : CommandFunction<PlaceOrder, Order>( pipelineContextFactory, logger ), IPlaceOrderCommand
{
    protected override FunctionAsync<PlaceOrder, Order> CreatePipeline()
    {
        return pipelines.Create<PlaceOrder, Order>( builder =>
            builder
                .ValidateAsync()
                .Pipe( PriceOrder )
                .PipeIf( QualifiesForDiscount, discount => discount
                    .Pipe( ApplyDiscount )
                )
                .CallAsync( SaveOrderAsync )
        );
    }

    private static Order PriceOrder( IPipelineContext context, PlaceOrder request )
    {
        var total = request.Lines.Sum( line => line.Quantity * line.UnitPrice );
        return new Order( Guid.NewGuid(), request.CustomerId, total );
    }

    private static bool QualifiesForDiscount( IPipelineContext context, Order order )
    {
        return order.Total >= 100;
    }

    private static Order ApplyDiscount( IPipelineContext context, Order order )
    {
        return order with { Total = order.Total * 0.9m };
    }

    private async Task SaveOrderAsync( IPipelineContext context, Order order )
    {
        await store.SaveAsync( order, context.CancellationToken );
        context.Logger?.LogInformation( "Saved order {OrderId}", order.Id );
    }
}
```

```csharp title="Orders/GetOrderCommand.cs" ins={5,15,22-25}
using Hyperbee.Pipeline;
using Hyperbee.Pipeline.Commands;
using Hyperbee.Pipeline.Context;
using Hyperbee.Pipeline.Validation;
using OrderService.Pipelines;

namespace OrderService.Orders;

public record GetOrder( Guid Id );

public interface IGetOrderCommand : ICommandFunction<GetOrder, Order?>;

public class GetOrderCommand(
    IOrderStore store,
    IReadOrdersPipelineFactory pipelines,
    IPipelineContextFactory pipelineContextFactory,
    ILogger<GetOrderCommand> logger
) : CommandFunction<GetOrder, Order?>( pipelineContextFactory, logger ), IGetOrderCommand
{
    protected override FunctionAsync<GetOrder, Order?> CreatePipeline()
    {
        return pipelines.Create<GetOrder, Order?>( builder =>
            builder
                .PipeAsync( FindOrderAsync )
        );
    }

    private async Task<Order?> FindOrderAsync( IPipelineContext context, GetOrder request )
    {
        var order = await store.FindAsync( request.Id, context.CancellationToken );

        if ( order is null )
            context.FailAfter( new NotFoundValidationFailure( nameof( GetOrder.Id ), $"Order {request.Id} was not found." ) );

        return order;
    }
}
```

Finally, register the profiles and factories:

```csharp title="Program.cs" ins={7,18}
using Hyperbee.Pipeline;
using Hyperbee.Pipeline.AspNetCore.Extensions;
using Hyperbee.Pipeline.Auth;
using Hyperbee.Pipeline.Validation;
using Hyperbee.Pipeline.Validation.FluentValidation;
using OrderService.Orders;
using OrderService.Pipelines;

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

Place an order as the writer. The service logs each step by name:

```text
Step PriceOrder took 00:00:00.0000154
Step ApplyDiscount took 00:00:00.0000061
Saved order 5f0c…
Step SaveOrderAsync took 00:00:00.0002310
```

There is also an entry for the validation step, `ValidateAsync`.

Place an order as the reader, and no steps are logged. The check in `OnAuthorize` runs before all of them.

## Next

Logs show one service at a time. [Part 6](telemetry.html) adds traces and metrics.

To read more, see [Pipeline Profiles](../pipeline-profiles.html).
