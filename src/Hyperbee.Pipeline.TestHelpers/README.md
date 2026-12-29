# Hyperbee.Pipeline.TestHelpers

The `Hyperbee.Pipeline.TestHelpers` library provides test fixtures and helpers for unit testing
`Hyperbee.Pipeline` commands with FluentValidation and NSubstitute.

## Examples

### Create a Test Pipeline Context

```csharp
// Default context with no validators
var factory = PipelineContextFactoryFixture.Default();

// Context with validators
var factoryWithValidators = new PipelineContextFactoryFixture()
    .WithValidator<OrderInput, OrderInputValidator>()
    .Create();
```

### Test a Command

```csharp
[Fact]
public async Task Should_return_result_when_input_is_valid()
{
    var factory = new PipelineContextFactoryFixture()
        .WithValidator<OrderInput, OrderInputValidator>()
        .Create();

    var logger = Substitute.For<ILogger<CreateOrderCommand>>();
    var command = new CreateOrderCommand( factory, logger );

    var (ctx, result) = await command.ExecuteAsync( new OrderInput { Name = "Widget" } );

    Assert.Null( ctx.Exception );
    Assert.NotNull( result );
}
```

### Mock a Command Procedure

`ICommandProcedure<TStart>` commands have no output. Mock them the same way as command functions:

```csharp
var procedure = Substitute.For<ICommandProcedure<OrderInput>>();

// Successful (no-output) result
procedure.MockSuccessfulResult();

var result = await procedure.ExecuteAsync( new OrderInput { Name = "Widget" } );
Assert.False( result.Context.IsError );

// Or an error result whose ThrowIfError() throws
procedure.MockExceptionCommandResult( new InvalidOperationException( "failed" ) );

var failed = await procedure.ExecuteAsync( new OrderInput { Name = "Widget" } );
Assert.True( failed.Context.IsError );
```

### Register a Middleware Provider

```csharp
// Set a default provider for all tests (e.g., in [AssemblyInitialize])
PipelineContextFactoryFixture.DefaultMiddlewareProvider = new LoggingMiddlewareProvider();

// Every fixture automatically includes it
var factory = PipelineContextFactoryFixture.Default();

// Or register per-fixture (overrides the default)
var factoryWithProvider = new PipelineContextFactoryFixture()
    .WithMiddlewareProvider<LoggingMiddlewareProvider>()
    .Create();

// Or with an instance
var factoryWithInstance = new PipelineContextFactoryFixture()
    .WithMiddlewareProvider( new LoggingMiddlewareProvider( logger ) )
    .Create();
```

### Register Custom Services

```csharp
var factory = new PipelineContextFactoryFixture()
    .WithValidator<OrderInput, OrderInputValidator>()
    .WithServices( services =>
    {
        services.AddSingleton( mockRepository );
        services.AddSingleton<IDateTimeProvider>( mockDateTimeProvider );
    } )
    .Create();
```

### Mock Command Functions

```csharp
var command = Substitute.For<ICommandFunction<Guid, Order>>();

// Mock a successful result
command.MockSuccessfulResult( new Order { Id = Guid.NewGuid(), Name = "Widget" } );

// Mock a validation failure
command.MockValidationFailureResult<Guid, Order>(
    new ValidationFailure( "Name", "Name is required." ) );

// Mock an exception
command.MockExceptionCommandResult<Guid, Order>(
    new InvalidOperationException( "Something went wrong." ) );
```

### Create Command Results Directly

```csharp
var success = CommandResultHelpers.CreateSuccess( new Order { Name = "Widget" } );

var failure = CommandResultHelpers.CreateValidationFailure<Order>(
    new ValidationFailure( "Name", "Name is required." ) );

var exception = CommandResultHelpers.CreateWithException<Order>(
    new InvalidOperationException( "Something went wrong." ) );
```

## Target frameworks

`net11.0`, `net10.0`, `netstandard2.1`. A `net8.0` or `net9.0` project resolves the
`netstandard2.1` asset; see the [repository README](../../README.md#target-frameworks).

On `netstandard2.1` this package depends on FluentValidation 11.12, the last release line
with a `netstandard2.1` asset. `net10.0` and `net11.0` use FluentValidation 12.
