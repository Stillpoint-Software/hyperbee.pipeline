---
title: Substitute Commands
description: "Replace a command in a test, and choose whether it succeeds, fails validation, or throws."
parent: Testing
nav_order: 2
---

# Substitute Commands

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
same results without a command, for example to test a [result mapper](../aspnetcore/result-mapper.html).

:::caution
The context of these results is a substitute. `IsValid`, `ValidationFailures`, `IsError`, `Exception`, `ThrowIfError`, and
`ThrowIfInvalid` work. Members that nobody set up return their default, so **`Success` is `false`, even for a successful result**, and
`IsCanceled` is always `false`.
:::

## Commands Used as a Step

The helpers set up `ExecuteAsync`. To substitute a command that is [composed](../commands/composing.html) into a pipeline, set up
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
