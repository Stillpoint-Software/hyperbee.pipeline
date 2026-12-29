---
title: Test Helper Reference
description: "Members of PipelineContextFactoryFixture and the helpers that substitute commands and command results."
parent: Reference
nav_order: 10
---

# Test Helper Reference

**Package:** `Hyperbee.Pipeline.TestHelpers` · **Namespace:** `Hyperbee.Pipeline.TestHelpers`

Guide: [Testing](../testing.html)

## PipelineContextFactoryFixture

```cs
public PipelineContextFactoryFixture WithValidator<TModel, TValidator>()
    where TModel : class
    where TValidator : FV.IValidator<TModel>, new();

public PipelineContextFactoryFixture WithValidator<TModel>( FV.IValidator<TModel> validator )
    where TModel : class;

public PipelineContextFactoryFixture WithMiddlewareProvider<TProvider>()
    where TProvider : class, IPipelineMiddlewareProvider, new();

public PipelineContextFactoryFixture WithMiddlewareProvider( IPipelineMiddlewareProvider provider );

public PipelineContextFactoryFixture WithServices( Action<IServiceCollection> configure );
```

Each returns the fixture, so that calls can be chained.

```cs
public IPipelineContextFactory Create();

public static IPipelineContextFactory Default();
```

`Create` returns the context factory for a command. `Default` returns one without validators or services of yours.

The static property `DefaultMiddlewareProvider` supplies a middleware provider to every fixture that does not set one.

Use one fixture per test, and create it in the test method. See [Test a command](../testing.html#test-a-command).

## Substitute a Command

```cs
public static void MockCommandFunction<TStart, TOutput>(
    this ICommandFunction<TStart, TOutput> commandFunction,
    Func<CommandResult<TOutput>> funcGetCommandResult );

public static void MockSuccessfulResult<TStart, TOutput>(
    this ICommandFunction<TStart, TOutput> commandFunction,
    TOutput output );

public static void MockValidationFailureResult<TStart, TOutput>(
    this ICommandFunction<TStart, TOutput> commandFunction,
    params ValidationFailure[] failures );

public static void MockExceptionCommandResult<TStart, TOutput>(
    this ICommandFunction<TStart, TOutput> commandFunction,
    Exception exception );

public static void MockSuccessfulResult<TStart>( this ICommandProcedure<TStart> commandProcedure );

public static void MockExceptionCommandResult<TStart>(
    this ICommandProcedure<TStart> commandProcedure,
    Exception exception );
```

These extend a command that was created with `Substitute.For`, and set what `ExecuteAsync` returns.

## Create a Result

```cs
public static CommandResult CreateSuccess();

public static CommandResult CreateWithException( Exception exception );

public static CommandResult<TOutput> CreateSuccess<TOutput>(
    TOutput result,
    Type? commandType = null );

public static CommandResult<TOutput> CreateValidationFailure<TOutput>(
    params ValidationFailure[] failures );

public static CommandResult<TOutput> CreateValidationFailure<TOutput>(
    Type? commandType,
    params ValidationFailure[] failures );

public static CommandResult<TOutput> CreateWithValidationResult<TOutput>(
    TOutput result,
    ValidationResult validationResult,
    Type? commandType = null );

public static CommandResult<TOutput> CreateWithException<TOutput>(
    Exception exception,
    Type? commandType = null );
```

The context of these results is a substitute, on which `Success` is always `false`. See
[Substitute a command](../testing.html#substitute-a-command).
