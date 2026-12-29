---
title: Authorization Reference
description: "Signatures and rules for RequireAuth, WithAuth, PipeIfClaim, GetClaimsPrincipal, and IClaimsPrincipalAccessor."
parent: Reference
nav_order: 7
---

# Authorization Reference

**Package:** `Hyperbee.Pipeline.Auth` · **Namespace:** `Hyperbee.Pipeline.Auth`

Guide: [Security](../security.html)

## RequireAuth

```cs
public static IPipelineBuilder<TStart, TOutput> RequireAuth<TStart, TOutput>(
    this IPipelineBuilder<TStart, TOutput> builder,
    Func<IPipelineContext, TStart, ClaimsPrincipal, bool> validateClaims );
```

A wrap that runs the steps before it only when the function returns `true`. It checks the **input of the pipeline**. Use it in
[`OnAuthorize`](middleware.html#pipelineprofile), or last in a pipeline.

## WithAuth

```cs
public static IPipelineStartBuilder<TStart, TOutput> WithAuth<TStart, TOutput>(
    this IPipelineStartBuilder<TStart, TOutput> builder,
    Func<IPipelineContext, TOutput, ClaimsPrincipal, bool> validateClaims );

public static IPipelineStartBuilder<TStart, TOutput> WithAuth<TStart, TOutput>(
    this IPipelineStartBuilder<TStart, TOutput> builder );
```

A step at the start of a pipeline that stops it when the function returns `false`. Without a function, it requires a user who is signed in.

:::caution
Wraps run before `WithAuth`. A cache in a wrap can answer before the check. Use `RequireAuth` when a pipeline has wraps.
:::

## PipeIfClaim

```cs
public static IPipelineBuilder<TStart, TNext> PipeIfClaim<TStart, TOutput, TNext>(
    this IPipelineBuilder<TStart, TOutput> builder,
    Claim claim,
    Func<IPipelineStartBuilder<TOutput, TOutput>, IPipelineBuilder<TOutput, TNext>> childBuilder );
```

Runs the nested steps when the user has the claim, with the same type and value. Otherwise the value continues unchanged. It does not deny
anything.

## Denied Calls

`RequireAuth` and `WithAuth` stop the pipeline with an `IResult` as the cancellation value:

| Caller | Status |
| ------ | ------ |
| Not signed in | 401 |
| Signed in, but not allowed | 403 |

`context.IsCanceled` is `true`, and the result is the default of the type.

## GetClaimsPrincipal

```cs
public static ClaimsPrincipal GetClaimsPrincipal( this IPipelineContext context );
```

Returns the current user. The context must be able to resolve `IClaimsPrincipalAccessor`.

## IClaimsPrincipalAccessor

Its one property, `ClaimsPrincipal`, returns the current user. `HttpClaimsAccessor` reads it from the HTTP request. Implement it for
[other hosts](../security/current-user.html#elsewhere), and register it with
[`AddClaimPrincipalAccessor`](dependency-injection.html#current-user).
