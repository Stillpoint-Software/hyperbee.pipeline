---
title: ASP.NET Core Reference
description: "Signatures and rules for ToResult, ToFileResult, WithHeader, WithNoContent, and ResultMapper."
parent: Reference
nav_order: 8
---

# ASP.NET Core Reference

**Package:** `Hyperbee.Pipeline.AspNetCore`

Guide: [ASP.NET Core](../aspnetcore.html)

## ToResult

**Namespace:** `Hyperbee.Pipeline.AspNetCore.Extensions`

```cs
public static IResult ToResult<T>(
    this CommandResult<T> commandResult,
    ResultMapper? mapper = null );

public static IResult ToResult<T>(
    this CommandResult<T> commandResult,
    Func<CommandResult<T>, IResult?> resultMapper,
    ResultMapper? mapper = null );

public static IResult ToResult<TSource, TResult>(
    this CommandResult<TSource> commandResult,
    Func<TSource, TResult?> contentSelector,
    ResultMapper? mapper = null );

public static IResult ToResult( this CommandResult commandResult, ResultMapper? mapper = null );

public static IResult ToResult(
    this CommandResult commandResult,
    Func<CommandResult, IResult?> resultMapper,
    ResultMapper? mapper = null );
```

| Parameter | Description |
| --------- | ----------- |
| `mapper` | The mapper for this result. The default is `ResultMapper.Default` |
| `contentSelector` | Chooses the body on success. If it returns an `IResult`, that is the response |
| `resultMapper` | Sees the whole result first. Return `null` to continue with the default |

Throws a `CommandException` when the mapper returns `null` for an exception.

## ToFileResult

```cs
public static IResult ToFileResult(
    this CommandResult<Stream> commandResult,
    string contentType = "application/json",
    ResultMapper? mapper = null );
```

Sends the stream on success, and maps every other outcome like `ToResult`.

## WithHeader and WithNoContent

```cs
public static IResult WithHeader( this IResult result, string name, string? value );

public static IResult WithNoContent( this IResult result );
```

`WithHeader` ignores a value that is `null` or empty. `WithNoContent` changes a successful response to 204.

## ResultMapper

**Namespace:** `Hyperbee.Pipeline.AspNetCore`

```cs
public virtual IResult? MapException( Exception exception );

public virtual int GetStatusCode( IValidationFailure failure );

public virtual IResult MapValidationFailures(
    IEnumerable<IValidationFailure> failures,
    int statusCode );

public virtual IResult? MapCancellation( object? cancellationValue );

public virtual IResult MapSuccess<T>( T result );

public virtual IResult MapSuccess();

public virtual int GetPriorityStatusCode( IEnumerable<IValidationFailure> failures );
```

| Method | Default |
| ------ | ------- |
| `MapException` | A 500 without details of the exception |
| `GetStatusCode` | The status of the [failure type](validation.html#failure-types) |
| `GetPriorityStatusCode` | 404, 403, 401, and then the lowest of the others |
| `MapValidationFailures` | Problem details with an `errors` list |
| `MapCancellation` | The cancellation value if it is an `IResult`, otherwise `null` |
| `MapSuccess` | 200, or 404 when the result is `null` |

### Create

```cs
public static ResultMapper Create(
    Func<Exception, IResult?>? mapException = null,
    Func<IValidationFailure, int>? getStatusCode = null,
    Func<IEnumerable<IValidationFailure>, int, IResult>? mapValidationFailures = null,
    Func<object?, IResult?>? mapCancellation = null );
```

Makes a mapper from functions. Those that are `null` keep their default. See [Result Mapper](../aspnetcore/result-mapper.html).
