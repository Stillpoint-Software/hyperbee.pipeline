---
title: Testing
description: "Test pipelines and commands with their validators, services, and claims checks, and substitute commands in other tests."
nav_order: 13
---

# Testing

Commands do not depend on HTTP, so most tests need no server: create the command, run it, and look at the context and the result.

`Hyperbee.Pipeline.TestHelpers` helps with the setup:

```bash
dotnet add package Hyperbee.Pipeline.TestHelpers
```

It works with any test framework. The examples use MSTest.

## Test a Pipeline

A pipeline without services needs only a new context:

```csharp
using Microsoft.VisualStudio.TestTools.UnitTesting;

[TestClass]
public class GreetingTests
{
    [TestMethod]
    public async Task Should_greet_by_name()
    {
        var greet = PipelineFactory
            .Start<string>()
            .Pipe( ( ctx, name ) => $"Hello {name}" )
            .Build();

        var context = new PipelineContext();
        var result = await greet( context, "Ada" );

        context.ThrowIfError();
        Assert.AreEqual( "Hello Ada", result );
    }
}
```

Call `ThrowIfError` before you check the result. The test then fails with the real exception, and not with "expected Hello Ada but was null".

## Test a Command

`PipelineContextFactoryFixture` builds the `IPipelineContextFactory` that a command needs:

```csharp
using FluentValidation;
using Hyperbee.Pipeline.TestHelpers;
using Hyperbee.Pipeline.Validation;
using Microsoft.VisualStudio.TestTools.UnitTesting;

public class PlaceOrderCommand( IOrderStore store, IPipelineContextFactory pipelineContextFactory, ILogger<PlaceOrderCommand> logger )
    : CommandFunction<PlaceOrder, Order>( pipelineContextFactory, logger )
{
    protected override FunctionAsync<PlaceOrder, Order> CreatePipeline()
    {
        return PipelineFactory
            .Start<PlaceOrder>()
            .ValidateAsync()
            .Pipe( ( ctx, request ) => new Order( Guid.NewGuid(), request.CustomerId, 10 ) )
            .CallAsync( ( ctx, order ) => store.SaveAsync( order, ctx.CancellationToken ) )
            .Build();
    }
}

public class PlaceOrderValidator : AbstractValidator<PlaceOrder>
{
    public PlaceOrderValidator() => RuleFor( x => x.CustomerId ).NotEmpty();
}

[TestClass]
public class PlaceOrderCommandTests
{
    [TestMethod]
    public async Task Should_reject_missing_customer()
    {
        var contextFactory = new PipelineContextFactoryFixture()
            .WithValidator<PlaceOrder, PlaceOrderValidator>()
            .Create();

        var command = new PlaceOrderCommand( new InMemoryOrderStore(), contextFactory, NullLogger<PlaceOrderCommand>.Instance );

        var (context, _) = await command.ExecuteAsync( new PlaceOrder( "", [new OrderLine( "A1", 1, 9.5m )] ) );

        Assert.IsFalse( context.IsValid() );
        Assert.AreEqual( "CustomerId", context.ValidationFailures().Single().PropertyName );
    }
}
```

| Method | Adds |
| ------ | ---- |
| `WithValidator<TModel, TValidator>()` | A FluentValidation validator |
| `WithValidator( validator )` | A validator instance |
| `WithServices( services => … )` | Services for `context.ServiceProvider` |
| `WithMiddlewareProvider<TProvider>()` | An `IPipelineMiddlewareProvider` |
| `Create()` | Nothing. Returns the context factory |

`PipelineContextFactoryFixture.Default()` returns a factory without any of these.

:::note
Create the fixture in the test method, or in a helper that is not async, and use one per test. The fixture keeps its services in the async
flow of the test. A second fixture replaces the first, and one that is created in an awaited helper is lost when the helper returns.
Creating a context then throws "AsyncLocal context not found or mismatched".
:::

## In This Section

- [Claims and Profiles](testing/claims-and-profiles.html): test who may run a command, and the middleware around it.
- [Substitute Commands](testing/substitutes.html): replace a command that other code depends on.
- [Integration Tests](testing/integration-tests.html): test the endpoints with everything registered.

The [tutorial](tutorial/testing.html) adds a test project to a service.
