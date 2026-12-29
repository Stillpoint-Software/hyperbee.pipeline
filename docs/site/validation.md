---
title: Validation
description: "Validate values inside a pipeline with FluentValidation or your own validators, and stop with typed failures."
nav_order: 8
---

# Validation

Validation in a pipeline is a step. It looks up a validator for the current value, and cancels the pipeline when the value is not
valid. The failures are recorded on the context, where the caller finds them.

## Install

| Package | Use it to |
| ------- | --------- |
| `Hyperbee.Pipeline.Validation.FluentValidation` | Validate with [FluentValidation](https://docs.fluentvalidation.net/). Includes the package below |
| `Hyperbee.Pipeline.Validation` | Validate with your own validators, or only record failures from steps |

Most applications want the first:

```bash
dotnet add package Hyperbee.Pipeline.Validation.FluentValidation
```

## Quick Start

Write a FluentValidation validator, and register it:

```csharp
using FluentValidation;

public class PlaceOrderValidator : AbstractValidator<PlaceOrder>
{
    public PlaceOrderValidator()
    {
        RuleFor( x => x.CustomerId ).NotEmpty();
        RuleFor( x => x.Lines ).NotEmpty();
    }
}
```

```csharp
using Hyperbee.Pipeline.Validation;
using Hyperbee.Pipeline.Validation.FluentValidation;

services.AddPipeline( includeAllServices: true );
services.AddPipelineValidation( config => config
    .UseFluentValidation( options => options
        .ScanAssembly( typeof( PlaceOrderValidator ).Assembly, ServiceLifetime.Singleton )
    )
);
```

Add `ValidateAsync` to a pipeline:

```csharp
using Hyperbee.Pipeline.Validation;
using Hyperbee.Pipeline.Validation.FluentValidation;

var provider = services
    .AddPipelineValidation( config => config
        .UseFluentValidation( options => options
            .ScanAssembly( typeof( PlaceOrderValidator ).Assembly, ServiceLifetime.Singleton )
        )
    )
    .BuildServiceProvider();

var placeOrder = PipelineFactory
    .Start<PlaceOrder>()
    .ValidateAsync()
    .Call( ( ctx, request ) => Console.WriteLine( "Never reached" ) )
    .Build();

var context = PipelineContextFactory.CreateFactory( provider, resetFactory: true ).Create( logger );
await placeOrder( context, new PlaceOrder( "", [] ) );

foreach ( var failure in context.ValidationFailures() )
    Console.WriteLine( $"{failure.PropertyName}: {failure.ErrorMessage}" );
```

```text title="Output"
CustomerId: 'Customer Id' must not be empty.
Lines: 'Lines' must not be empty.
```

In a command, `ExecuteAsync` creates the context for you, and [`ToResult`](aspnetcore.html) maps the failures to an HTTP response.

## Two Styles

| Style | Use it when |
| ----- | ----------- |
| `.ValidateAsync()` on the builder | You validate the current value at a fixed point |
| `ctx.ValidateAsync( value )` in a step | You validate something that the step just produced, or only sometimes |

See [Validation Steps](validation/steps.html) for both.

## What Happens on Failure

- The failures are stored on the context, and `context.IsValid()` returns `false`.
- The pipeline is canceled. Later steps do not run, and `context.Success` is `false`.
- No exception is recorded. `context.IsError` stays `false`.

## In This Section

- [Validation Steps](validation/steps.html): validate in a chain or in a step, and choose rule sets.
- [FluentValidation](validation/fluentvalidation.html): registration, scanning, and lifetimes.
- [Failures](validation/failures.html): typed failures, and how to surface them.
- [Custom Validators](validation/custom-validators.html): validate without FluentValidation.
