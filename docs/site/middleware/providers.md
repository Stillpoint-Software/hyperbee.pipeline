---
title: Middleware Providers
description: "Define hooks and wraps once in an IPipelineMiddlewareProvider and inject them into every command."
parent: Middleware
nav_order: 4
---

# Middleware Providers

A provider is an injectable class that holds one set of hooks and wraps. Use it when all your commands need the same middleware. When
different commands need different middleware, use [Pipeline Profiles](../pipeline-profiles.html).

## Define a Provider

Implement `IPipelineMiddlewareProvider`:

```csharp
public class LoggingMiddlewareProvider( ILogger<LoggingMiddlewareProvider> logger ) : IPipelineMiddlewareProvider
{
    public IEnumerable<MiddlewareAsync<object, object>> Hooks =>
    [
        async ( context, argument, next ) =>
        {
            logger.LogDebug( "Begin {Step}", context.Name );
            var result = await next( context, argument );
            logger.LogDebug( "End {Step}", context.Name );

            return result;
        }
    ];

    public IEnumerable<MiddlewareAsync<object, object>> Wraps =>
    [
        async ( context, argument, next ) =>
        {
            using var scope = logger.BeginScope( "Run {RunId}", Guid.NewGuid() );
            return await next( context, argument );
        }
    ];
}
```

Unlike `WrapAsync`, the wraps of a provider use `object` for both types, because one provider serves pipelines of any type. The
last item of each list is the outermost.

Register it:

```csharp
services.AddSingleton<IPipelineMiddlewareProvider, LoggingMiddlewareProvider>();
```

## Use It in a Command

Pass the provider to `PipelineFactory.Create`. It applies the hooks after `Start`, and the wraps before `Build`:

```csharp
public interface IArchiveOrderCommand : ICommandFunction<Order, Guid>;

public class ArchiveOrderCommand(
    IPipelineMiddlewareProvider middleware,
    IOrderStore store,
    IPipelineContextFactory pipelineContextFactory,
    ILogger<ArchiveOrderCommand> logger
) : CommandFunction<Order, Guid>( pipelineContextFactory, logger ), IArchiveOrderCommand
{
    protected override FunctionAsync<Order, Guid> CreatePipeline()
    {
        return PipelineFactory.Create<Order, Guid>( middleware, builder =>
            builder
                .CallAsync( ArchiveAsync )
                .Pipe( ( ctx, order ) => order.Id )
        );
    }

    private async Task ArchiveAsync( IPipelineContext context, Order order )
    {
        await store.SaveAsync( order, context.CancellationToken );
    }
}
```

For a `CommandProcedure`, use `PipelineFactory.CreateProcedure`.

## Apply It Yourself

`UseHooks` and `UseWraps` do the same as separate calls. Use them to add your own middleware inside or outside the provider's:

```csharp
public class ReportPipeline( IPipelineMiddlewareProvider provider )
{
    public FunctionAsync<string, string> Create()
    {
        return PipelineFactory
            .Start<string>()
            .UseHooks( provider )
            .Pipe( ( ctx, arg ) => arg.ToUpper() )
            .UseWraps( provider )
            .Build();
    }
}
```

Both do nothing when the provider is `null` or its list is empty, so a provider can supply only one kind.
