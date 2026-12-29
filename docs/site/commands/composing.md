---
title: Composing Commands
description: "Use one command as a step in another with PipeAsync, CallAsync, PipeIf, and CallIf, on a shared context."
parent: Commands
nav_order: 1
---

# Composing Commands

Large operations are made from smaller ones. Inject a command into another, and use it as a step.

## Use a Command as a Step

| Method | Accepts | Value afterward |
| ------ | ------- | --------------- |
| `PipeAsync( command )` | A command function | The result of the command |
| `CallAsync( command )` | A command procedure | Unchanged |
| `PipeIf( condition, command )` | A command function | The result, when the condition is true |
| `CallIf( condition, command )` | A command procedure | Unchanged |

```csharp
public interface IPriceOrderCommand : ICommandFunction<PlaceOrder, Order>;
public interface IApplyDiscountCommand : ICommandFunction<Order, Order>;
public interface ISendReceiptCommand : ICommandProcedure<Order>;

public interface ICheckoutCommand : ICommandFunction<PlaceOrder, Order>;

public class CheckoutCommand(
    IPriceOrderCommand priceOrder,
    IApplyDiscountCommand applyDiscount,
    ISendReceiptCommand sendReceipt,
    IPipelineContextFactory pipelineContextFactory,
    ILogger<CheckoutCommand> logger
) : CommandFunction<PlaceOrder, Order>( pipelineContextFactory, logger ), ICheckoutCommand
{
    protected override FunctionAsync<PlaceOrder, Order> CreatePipeline()
    {
        return PipelineFactory
            .Start<PlaceOrder>()
            .PipeAsync( priceOrder )
            .PipeIf( ( ctx, order ) => order.Total >= 100, applyDiscount )
            .CallAsync( sendReceipt )
            .Build();
    }
}
```

## When the Types Do Not Match

Pass a selector to turn the current value into the input of the command:

```csharp
public interface IFindCustomerCommand : ICommandFunction<string, Customer>;
public interface INotifyCustomerCommand : ICommandProcedure<string>;

public class OrderPipelines( IFindCustomerCommand findCustomer, INotifyCustomerCommand notifyCustomer )
{
    public FunctionAsync<Order, Customer> GetCustomer()
    {
        return PipelineFactory
            .Start<Order>()
            .PipeAsync( findCustomer, ( ctx, order ) => order.CustomerId )
            .Build();
    }

    public FunctionAsync<Order, Order> Notify()
    {
        return PipelineFactory
            .Start<Order>()
            .CallAsync( notifyCustomer, ( ctx, order ) => order.CustomerId )
            .Build();
    }
}
```

With `CallAsync` the order is still the current value afterward. With `PipeAsync` it is replaced. To keep both, call
`PipelineFunction` in a step of your own:

```csharp
public class OrderSummaries( IFindCustomerCommand findCustomer )
{
    public FunctionAsync<Order, string> Create()
    {
        return PipelineFactory
            .Start<Order>()
            .PipeAsync( async ( ctx, order ) =>
            {
                var customer = await findCustomer.PipelineFunction( ctx, order.CustomerId );
                return $"{customer?.Name}: {order.Total}";
            } )
            .Build();
    }
}
```

If the command fails there, the rest of that step still runs, with a missing result. The pipeline halts after the step.

## Compose, or Call ExecuteAsync

A composed command runs on the context of the outer pipeline. `ExecuteAsync` creates a new one:

| | Composed | `ExecuteAsync` in a step |
| --- | --- | --- |
| Context, items, and cancellation | Shared | Separate |
| An error or a cancellation inside | Halts the outer pipeline | Stays in the `CommandResult`, for you to check |
| `context.Logger` | The logger of the outer command | The logger of the inner command |

Compose by default. Use `ExecuteAsync` when the inner operation may fail without failing the outer one, and pass on the token:

```csharp
public class BestEffortReceipt( ISendReceiptCommand sendReceipt )
{
    public FunctionAsync<Order, Order> Create()
    {
        return PipelineFactory
            .Start<Order>()
            .CallAsync( async ( ctx, order ) =>
            {
                var result = await sendReceipt.ExecuteAsync( order, ctx.CancellationToken );

                if ( result.Context.IsError )
                    ctx.Logger?.LogWarning( result.Context.Exception, "The receipt was not sent" );
            } )
            .Build();
    }
}
```

## Middleware

A composed command keeps its own middleware. The hooks of the outer pipeline surround it as one step, and do not reach its steps. The
wraps of the outer pipeline surround it together with the other steps.

This means that each command in a composition runs its own claims check, transaction, and timing. See
[Composing commands with profiles](../pipeline-profiles.html#composing-commands).

## Lifetimes

The outer command holds the inner ones for as long as it lives. A singleton must not inject a scoped command, or a command that
depends on a scoped service. See [Lifetimes](../dependency-injection.html#lifetimes).
