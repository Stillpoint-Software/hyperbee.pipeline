---
title: Validation Reference
description: "Validation steps, context methods, failure types, and the validator interfaces."
parent: Reference
nav_order: 6
---

# Validation Reference

**Package:** `Hyperbee.Pipeline.Validation` · **Namespace:** `Hyperbee.Pipeline.Validation`

Guide: [Validation](../validation.html)

## Steps

### ValidateAsync

```cs
public static IPipelineBuilder<TInput, TOutput> ValidateAsync<TInput, TOutput>(
    this IPipelineBuilder<TInput, TOutput> builder )
    where TOutput : class;

public static IPipelineBuilder<TInput, TOutput> ValidateAsync<TInput, TOutput>(
    this IPipelineBuilder<TInput, TOutput> builder,
    string? ruleSet,
    bool includeDefaultRules = true )
    where TOutput : class;

public static IPipelineBuilder<TInput, TOutput> ValidateAsync<TInput, TOutput>(
    this IPipelineBuilder<TInput, TOutput> builder,
    Func<IPipelineContext, TOutput, string?> ruleSetSelector,
    bool includeDefaultRules = true )
    where TOutput : class;
```

Validates the current value with the registered `IValidator<TOutput>`. When it is not valid, records the failures and stops the pipeline.

- `ruleSet` can name several rule sets, separated by commas.
- `includeDefaultRules` also runs the rules that are in no rule set.
- A `null` value counts as valid.
- A missing validator, or a missing provider, is recorded as a validation failure.

### IfValidAsync

```cs
public static IPipelineBuilder<TInput, TOutput> IfValidAsync<TInput, TOutput>(
    this IPipelineBuilder<TInput, TOutput> pipeline,
    Func<IPipelineBuilder<TOutput, TOutput>, IPipelineBuilder> builder )
    where TOutput : class;
```

Validates, and runs the nested steps when the value is valid. Otherwise the pipeline stops, including the steps after `IfValidAsync`.

### ValidateAndCancelOnFailureAsync

```cs
public static IPipelineBuilder<TInput, TOutput> ValidateAndCancelOnFailureAsync<TInput, TOutput>(
    this IPipelineBuilder<TInput, TOutput> pipeline )
    where TOutput : class;
```

The same as `ValidateAsync`, which also stops the pipeline. Prefer the shorter name.

### CancelWithValidationResult

```cs
public static IPipelineBuilder<TInput, TOutput> CancelWithValidationResult<TInput, TOutput>(
    this IPipelineBuilder<TInput, TOutput> pipeline,
    IValidationFailure validationFailure );
```

Always records the failure and stops. Use it inside [`CallIf`](builders.html#conditions).

## In a Step

### Validate

```cs
public static async Task<bool> ValidateAsync<T>( this IPipelineContext context, T argument )
    where T : class;

public static async Task<bool> ValidateAsync<T>(
    this IPipelineContext context,
    T argument,
    string? ruleSet,
    bool includeDefaultRules = true )
    where T : class;

public static async Task<bool> ValidateAsync<T>(
    this IPipelineContext context,
    T argument,
    Func<IPipelineContext, T, string?> ruleSetSelector,
    bool includeDefaultRules = true )
    where T : class;
```

Validates any value, and returns whether the context is valid.

### Record Failures

```cs
public static void FailAfter( this IPipelineContext context, IValidationFailure validationFailure );

public static void FailAfter(
    this IPipelineContext context,
    string message,
    int code,
    [CallerMemberName] string propertyName = default! );

public static void FailAfter(
    this IPipelineContext context,
    string message,
    [CallerMemberName] string propertyName = default! );
```

Records the failure and stops the pipeline after the current step. `propertyName` defaults to the name of the calling method.

```cs
public static void SetValidationResult(
    this IPipelineContext context,
    IValidationResult validationResult,
    ValidationAction validationAction = ValidationAction.ContinueAfter );

public static void SetValidationResult(
    this IPipelineContext context,
    IReadOnlyList<IValidationFailure> validationFailures,
    ValidationAction validationAction = ValidationAction.ContinueAfter );

public static void SetValidationResult(
    this IPipelineContext context,
    IValidationFailure validationFailure,
    ValidationAction validationAction = ValidationAction.ContinueAfter );

public static void AddValidationResult(
    this IPipelineContext context,
    IValidationFailure validationFailure,
    ValidationAction validationAction = ValidationAction.ContinueAfter );

public static void ClearValidationResult( this IPipelineContext context );
```

| Method | Effect |
| ------ | ------ |
| `SetValidationResult` | Replaces the failures that were recorded before |
| `AddValidationResult` | Adds to them. If there are any already, `validationAction` is ignored |
| `ClearValidationResult` | Removes them |

| `ValidationAction` | Effect |
| ------------------ | ------ |
| `ContinueAfter` | The next steps run. This is the default |
| `CancelAfter` | The pipeline stops after the current step |

### Read Failures

```cs
public static IValidationResult? GetValidationResult( this IPipelineContext context );

public static bool IsValid( this IPipelineContext context );

public static IEnumerable<IValidationFailure> ValidationFailures( this IPipelineContext context );

public static void ThrowIfInvalid( this IPipelineContext context );
```

`ThrowIfInvalid` throws a `PipelineValidationException`, whose `ValidationResult` holds the failures.

## Failure Types

| Type | HTTP status |
| ---- | ----------- |
| `ValidationFailure` | 422 |
| `ApplicationValidationFailure` | 422 |
| `NotFoundValidationFailure` | 404 |
| `ForbiddenValidationFailure` | 403 |
| `UnauthorizedValidationFailure` | 401 |

Each is created with `( propertyName, errorMessage )`, and has these members:

```cs
public interface IValidationFailure
{
    string PropertyName { get; }
    string ErrorMessage { get; }
    string? ErrorCode { get; set; }
    object? AttemptedValue { get; }
}
```

The status applies in [`ToResult`](aspnetcore.html#toresult). Derive from `ApplicationValidationFailure` to
[add a type](../aspnetcore/result-mapper.html#add-a-failure-type).

## Validator Interfaces

Implement these to use a library other than FluentValidation. See [Custom Validators](../validation/custom-validators.html).

```cs
public interface IValidator<in T> where T : class
{
    Task<IValidationResult> ValidateAsync( T instance, CancellationToken cancellationToken = default );
    Task<IValidationResult> ValidateAsync( T instance, Action<IValidationContext> configure, CancellationToken cancellationToken = default );
}
```

```cs
public interface IValidatorProvider
{
    IValidator<T>? For<T>() where T : class;
}
```

```cs
public interface IValidationContext
{
    void IncludeRuleSets( params string[] ruleSets );
}
```

```cs
public interface IValidationResult
{
    bool IsValid { get; }
    IList<IValidationFailure> Errors { get; }
}
```
