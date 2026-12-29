---
title: Security
description: "Check a user's claims inside the pipeline, so that a command is protected wherever it is called from."
nav_order: 9
---

# Security

`Hyperbee.Pipeline.Auth` checks the claims of the current user as part of a pipeline.

```bash
dotnet add package Hyperbee.Pipeline.Auth
```

## Why Check in the Pipeline

Attributes and endpoint policies protect a URL. The same command may also be called from a second endpoint, from another command, or
from a message handler, and each caller has to remember the check.

A check in the command protects the operation itself. It also sees the input, so it can answer "may this user ship *this*
order?" and not only "may this user ship orders?".

Authentication stays where it is. ASP.NET Core still decides who the user is, and the pipeline decides what they may do. Use endpoint
policies as well if you want requests rejected early.

## A Protected Pipeline

```csharp
using Hyperbee.Pipeline.Auth;

var closeAccount = PipelineFactory
    .Start<string>()
    .CallAsync( async ( ctx, accountId ) => await Task.CompletedTask )
    .RequireAuth( ( ctx, accountId, user ) => user.HasClaim( "role", "admin" ) )
    .Build();
```

`RequireAuth` is a [wrap](middleware/wraps.html). As the last call before `Build`, it runs before everything else in the pipeline.
When the check returns `false`, nothing inside runs, and the pipeline is canceled with an HTTP result:

| The user is | Result |
| ----------- | ------ |
| Not authenticated | `401 Unauthorized` |
| Authenticated, without the claim | `403 Forbidden` |

[`ToResult`](aspnetcore.html) returns that response from an endpoint.

## Set It Up

```csharp
using Hyperbee.Pipeline.Auth;

builder.Services.AddAuthentication().AddJwtBearer();
builder.Services.AddHttpContextAccessor();
builder.Services.AddClaimPrincipalAccessor();
builder.Services.AddPipeline( includeAllServices: true );
```

## Choose a Check

| Method | Checks | Use it for |
| ------ | ------ | ---------- |
| [`RequireAuth`](security/claims-checks.html#requireauth) | Before everything before it in the chain | Protecting a command. The usual choice |
| [`OnAuthorize` in a profile](pipeline-profiles.html#checking-claims-in-a-profile) | Before everything | Protecting every command of a kind |
| [`WithAuth`](security/claims-checks.html#withauth) | As a step, inside the wraps | Pipelines without wraps that could skip it |
| [`PipeIfClaim`](security/claims-checks.html#pipeifclaim) | At one point in the pipeline | Doing more for some users, without denying the others |

## In This Section

- [The Current User](security/current-user.html): where the user comes from, in web applications and elsewhere.
- [Claims Checks](security/claims-checks.html): the checks in detail, with policies and ownership.
- [Hardening](security/hardening.html): caches, audit logs, and sensitive data.
