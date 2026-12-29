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

## Test Claims Checks

Give the fixture a user, and test at least one caller who should be denied:

```csharp
using System.Security.Claims;
using Hyperbee.Pipeline.Auth;
using Hyperbee.Pipeline.TestHelpers;

var contextFactory = new PipelineContextFactoryFixture()
    .WithServices( services => services.AddClaimPrincipalAccessor( new TestUser( "reader" ) ) )
    .Create();

var pipeline = PipelineFactory
    .Start<string>()
    .Call( ( ctx, arg ) => Console.WriteLine( "Never reached" ) )
    .RequireAuth( ( ctx, arg, user ) => user.HasClaim( "role", "admin" ) )
    .Build();

var context = contextFactory.Create( logger );
await pipeline( context, "x" );

Console.WriteLine( ((IStatusCodeHttpResult) context.CancellationValue).StatusCode ); // 403

public class TestUser( string role ) : IClaimsPrincipalAccessor
{
    public ClaimsPrincipal ClaimsPrincipal { get; } =
        new( new ClaimsIdentity( [new Claim( "role", role )], authenticationType: "Test" ) );
}
```

## Test with Profiles

Create the pipeline factory from the real profiles. The test then covers the middleware that production uses:

```csharp
public class RetryProfile : PipelineProfile;

public class DefaultProfile : PipelineProfile;

public interface IHttpPipelineFactory : IComposedPipelineFactory;

public class HttpPipelineFactory( RetryProfile retry, DefaultProfile common )
    : ComposedPipelineFactory( retry, common ), IHttpPipelineFactory;

public static class TestPipelines
{
    public static IHttpPipelineFactory Http() => new HttpPipelineFactory( new RetryProfile(), new DefaultProfile() );
}
```

## Substitute a Command

When the code under test uses a command, replace the command. The helpers build on [NSubstitute](https://nsubstitute.github.io/):

```csharp
using Hyperbee.Pipeline.TestHelpers;
using Hyperbee.Pipeline.Validation;
using NSubstitute;

var getOrder = Substitute.For<ICommandFunction<Guid, Order>>();

getOrder.MockSuccessfulResult( new Order( Guid.Empty, "c-1", 10 ) );
Console.WriteLine( (await getOrder.ExecuteAsync( Guid.Empty )).Result.CustomerId ); // c-1

getOrder.MockValidationFailureResult( new ValidationFailure( "Id", "Not found." ) );
Console.WriteLine( (await getOrder.ExecuteAsync( Guid.Empty )).Context.IsValid() ); // False

getOrder.MockExceptionCommandResult( new TimeoutException() );
Console.WriteLine( (await getOrder.ExecuteAsync( Guid.Empty )).Context.IsError );   // True
```

`MockSuccessfulResult` and `MockExceptionCommandResult` also work for an `ICommandProcedure<TStart>`. `CommandResultHelpers` creates the
same results without a command, for example to test a [result mapper](aspnetcore/result-mapper.html).

:::caution
The context of these results is a substitute. `IsValid`, `ValidationFailures`, `IsError`, `Exception`, `ThrowIfError`, and
`ThrowIfInvalid` work. Members that nobody set up return their default, so **`Success` is `false`, even for a successful result**, and
`IsCanceled` is always `false`.
:::

The helpers set up `ExecuteAsync`. To substitute a command that is [composed](commands/composing.html) into a pipeline, set up
`PipelineFunction`, which is what the outer pipeline calls:

```csharp
using NSubstitute;

var getPrice = Substitute.For<ICommandFunction<string, decimal>>();
getPrice.PipelineFunction.Returns( ( ctx, sku ) => Task.FromResult( 9.5m ) );

var pipeline = PipelineFactory
    .Start<string>()
    .PipeAsync( getPrice )
    .Pipe( ( ctx, price ) => price * 2 )
    .Build();

Console.WriteLine( await pipeline( new PipelineContext(), "A1" ) == 19m ); // True
```

Set it up before you build the pipeline.

## Integration Tests

`WebApplicationFactory` tests the endpoints with everything registered as in production. Keep in mind that the
[context factory is one per process](dependency-injection.html#one-factory-per-process). When a test run starts several applications, the
second one would use the services of the first. Reset the factory when each application starts:

```csharp
using Microsoft.AspNetCore.Mvc.Testing;

public class OrdersApplication<TProgram> : WebApplicationFactory<TProgram> where TProgram : class
{
    protected override void ConfigureWebHost( IWebHostBuilder builder )
    {
        builder.ConfigureServices( services =>
            services.AddSingleton( provider =>
                PipelineContextFactory.CreateFactory( provider, resetFactory: true )
            )
        );
    }
}
```

This registration replaces the one from `AddPipeline`. Do not run test classes that start different applications in parallel.
