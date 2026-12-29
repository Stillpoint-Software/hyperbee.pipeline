---
title: Validation Steps
description: "Validate the current value with builder.ValidateAsync, or any value inside a step with context.ValidateAsync, with rule sets."
parent: Validation
nav_order: 1
---

# Validation Steps

## Validate the Current Value

`ValidateAsync` on the builder validates the value at that point, and passes it on when it is valid:

```csharp
using Hyperbee.Pipeline.Validation;

var pipeline = PipelineFactory
    .Start<PlaceOrder>()
    .ValidateAsync()
    .Pipe( ( ctx, request ) => new Order( Guid.NewGuid(), request.CustomerId, 0 ) )
    .ValidateAsync()
    .Build();
```

You can validate more than once. The second call above validates the `Order`, with the validator for that type.

Validate as early as possible, so that no step does work for a request that will be rejected.

- The value must be a reference type.
- **`null` is not validated.** The step lets it through. If `null` is possible, check for it in a step before.
- **A missing validator is a failure.** When none is registered for the type, the pipeline is canceled with a failure that says so.

## Validate Inside a Step

`ValidateAsync` on the context validates any object. It returns `true` when the object is valid. Otherwise it records the failures,
cancels the pipeline, and returns `false`:

```csharp
using Hyperbee.Pipeline.Validation;

var pipeline = PipelineFactory
    .Start<Guid>()
    .PipeAsync( async ( ctx, id ) =>
    {
        var order = await store.FindAsync( id, ctx.CancellationToken );

        if ( !await ctx.ValidateAsync( order ) )
            return null; // the pipeline stops after this step

        return order;
    } )
    .Build();
```

## Choose Rule Sets

A FluentValidation rule set is a named group of rules. Pass its name to run it together with the rules outside any set:

```csharp
using FluentValidation;
using Hyperbee.Pipeline.Validation;

public class OrderValidator : AbstractValidator<Order>
{
    public OrderValidator()
    {
        RuleFor( x => x.CustomerId ).NotEmpty();

        RuleSet( "Premium", () => RuleFor( x => x.Total ).GreaterThan( 100 ) );
    }
}

public static class OrderPipelines
{
    // Always the same rule set.
    public static FunctionAsync<Order, Order> Premium() => PipelineFactory
        .Start<Order>()
        .ValidateAsync( "Premium" )
        .Build();

    // Chosen for each run.
    public static FunctionAsync<Order, Order> ByTotal() => PipelineFactory
        .Start<Order>()
        .ValidateAsync( ( ctx, order ) => order.Total > 1000 ? "Premium" : null )
        .Build();
}
```

| Argument | Runs |
| -------- | ---- |
| `"Premium"` | The set, and the rules outside any set |
| `"Create,Common"` | Both sets, and the rules outside any set |
| `"*"` | Every rule |
| `null` or an empty string | Only the rules outside any set |
| `"Premium", includeDefaultRules: false` | Only the set |

`context.ValidateAsync` accepts the same arguments after the object.

## Run Steps Only for Valid Values

`IfValidAsync` validates, and then runs a child pipeline for its side effects:

```csharp
using Hyperbee.Pipeline.Validation;

var pipeline = PipelineFactory
    .Start<Order>()
    .IfValidAsync( builder => builder
        .CallAsync( async ( ctx, order ) => await store.SaveAsync( order, ctx.CancellationToken ) )
    )
    .Build();
```

A failure cancels the whole pipeline, and not only the child. The steps after `IfValidAsync` therefore run only for valid
values too, and `.ValidateAsync()` followed by the steps does the same.

To continue with an invalid value, record the failure without canceling. See
[Record a failure and continue](failures.html#record-a-failure-and-continue).
