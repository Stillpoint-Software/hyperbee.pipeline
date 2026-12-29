---
title: FluentValidation
description: "Register FluentValidation validators for pipelines by scanning assemblies, and choose the right validator lifetime."
parent: Validation
nav_order: 2
---

# FluentValidation

`Hyperbee.Pipeline.Validation.FluentValidation` connects pipelines to your FluentValidation validators. The validators need no
changes.

## Scan for Validators

```csharp
using Hyperbee.Pipeline.Validation;
using Hyperbee.Pipeline.Validation.FluentValidation;

services.AddPipelineValidation( config => config
    .UseFluentValidation( options => options
        .ScanAssembly( typeof( PlaceOrder ).Assembly, ServiceLifetime.Singleton )
    )
);
```

| Parameter | Default | Description |
| --------- | ------- | ----------- |
| `assembly` | | The assembly to scan |
| `lifetime` | `Scoped` | The lifetime of the validators. See below |
| `includeInternalTypes` | `false` | Also register `internal` validators |

Call `ScanAssembly` again for each further assembly.

## Validator Lifetimes

Register validators as singletons.

The validator provider is a singleton, and resolves validators from the root container. A validator with the default lifetime,
`Scoped`, cannot be resolved there when the container checks scopes, as ASP.NET Core does in the development environment. The
pipeline then records this error:

```text
InvalidOperationException: Cannot resolve scoped service 'FluentValidation.IValidator`1[PlaceOrder]' from root provider.
```

Validators are usually stateless, so a singleton is a good fit. `Transient` also works.

A validator that needs a scoped service, such as a `DbContext`, should not be used this way. Do the check in a step of the command,
which can inject the service, and record the outcome with [`FailAfter`](failures.html#record-a-failure). The validator then
covers the shape of the input, and the step covers the rules that need data.

## Register Validators Yourself

Leave out the scan when the validators are already registered:

```csharp
using FluentValidation;
using Hyperbee.Pipeline.Validation;
using Hyperbee.Pipeline.Validation.FluentValidation;

public class RefundRequest
{
    public decimal Amount { get; set; }
}

public class RefundRequestValidator : AbstractValidator<RefundRequest>
{
    public RefundRequestValidator() => RuleFor( x => x.Amount ).GreaterThan( 0 );
}

public static class RefundServices
{
    public static IServiceCollection AddRefunds( this IServiceCollection services )
    {
        services.AddValidatorsFromAssemblyContaining<RefundRequestValidator>( ServiceLifetime.Singleton );
        services.AddPipelineValidation( config => config.UseFluentValidation() );

        return services;
    }
}
```

## Make the Validators Available

`ValidateAsync` looks for `IValidatorProvider` in `context.ServiceProvider`. With `AddPipeline( includeAllServices: true )` it is
there. If you select the services of the context yourself, forward it:

```csharp
using Hyperbee.Pipeline.Validation;

services.AddPipeline( ( factoryServices, rootProvider ) =>
{
    factoryServices.ProxyService<IValidatorProvider>( rootProvider );
} );
```

## Versions

The adapter uses FluentValidation 12 on `net10.0` and later, and 11.12 on `netstandard2.1`.
