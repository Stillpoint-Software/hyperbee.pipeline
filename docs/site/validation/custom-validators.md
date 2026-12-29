---
title: Custom Validators
description: "Validate pipelines without FluentValidation by implementing IValidator and IValidatorProvider, or mix both."
parent: Validation
nav_order: 4
---

# Custom Validators

`Hyperbee.Pipeline.Validation` does not depend on a validation framework. It asks an `IValidatorProvider` for an `IValidator<T>`, and
you can supply both.

## Write a Validator

```csharp
using Hyperbee.Pipeline.Validation;

public class OrderValidator : IValidator<Order>
{
    public Task<IValidationResult> ValidateAsync( Order instance, CancellationToken cancellationToken = default )
    {
        var failures = new List<IValidationFailure>();

        if ( string.IsNullOrEmpty( instance.CustomerId ) )
            failures.Add( new ValidationFailure( nameof( Order.CustomerId ), "A customer is required." ) );

        if ( instance.Total <= 0 )
            failures.Add( new ValidationFailure( nameof( Order.Total ), "The total must be positive." ) );

        return Task.FromResult<IValidationResult>( new ValidationResult( failures ) );
    }

    public Task<IValidationResult> ValidateAsync(
        Order instance,
        Action<IValidationContext> configure,
        CancellationToken cancellationToken = default )
    {
        return ValidateAsync( instance, cancellationToken );
    }
}
```

The second overload runs when the pipeline asks for rule sets. `configure` tells you which ones, through
`IValidationContext.IncludeRuleSets`. A validator without rule sets can ignore it.

## Write a Provider

The provider finds the validator for a type. This one takes it from the container:

```csharp
using Hyperbee.Pipeline.Validation;

public class ContainerValidatorProvider( IServiceProvider services ) : IValidatorProvider
{
    public IValidator<T> For<T>() where T : class
    {
        return services.GetService<IValidator<T>>();
    }
}
```

Register both, and use `ValidateAsync` as usual:

```csharp
using Hyperbee.Pipeline.Validation;

var provider = services
    .AddSingleton<IValidator<Order>, OrderValidator>()
    .AddSingleton<IValidatorProvider, ContainerValidatorProvider>()
    .BuildServiceProvider();

var pipeline = PipelineFactory
    .Start<Order>()
    .ValidateAsync()
    .Build();

var context = PipelineContextFactory.CreateFactory( provider, resetFactory: true ).Create( logger );
await pipeline( context, new Order( Guid.NewGuid(), "c-1", 0 ) );

Console.WriteLine( context.ValidationFailures().Single().ErrorMessage ); // The total must be positive.
```

## Mix with FluentValidation

A provider can try one source and then another. This one prefers your own validators, and falls back to FluentValidation:

```csharp
using Hyperbee.Pipeline.Validation;
using Hyperbee.Pipeline.Validation.FluentValidation;

public class CompositeValidatorProvider( IServiceProvider services ) : IValidatorProvider
{
    private readonly FluentValidatorProvider _fluentValidation = new( services );

    public IValidator<T> For<T>() where T : class
    {
        return services.GetService<IValidator<T>>() ?? _fluentValidation.For<T>();
    }
}
```

`UseFluentValidation` registers its own provider. Register yours after it, so that yours is the one that the container returns:

```csharp
using Hyperbee.Pipeline.Validation;
using Hyperbee.Pipeline.Validation.FluentValidation;

services.AddPipelineValidation( config => config
    .UseFluentValidation( options => options
        .ScanAssembly( typeof( Order ).Assembly, ServiceLifetime.Singleton )
    )
);

services.AddSingleton<IValidatorProvider, CompositeValidatorProvider>();
```

:::note
Both libraries have a type named `IValidator<T>`. In a file that uses both, give one an alias, such as
`using FV = FluentValidation;`.
:::
