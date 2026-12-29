---
title: "Tutorial: Order Service"
description: "Build a small order API step by step, from a first pipeline to a validated, secured, traced, and tested service."
nav_order: 3
---

# Tutorial: Build an Order Service

In this tutorial you build a small HTTP API that places and reads orders. You start with one pipeline in one file, and add
one concern at a time until you have the structure of a production service.

Each part starts from the code that the previous part finished with, so follow them in order.

| Part | You add | You learn |
| ---- | ------- | --------- |
| [1. Build a pipeline](tutorial/pipeline.html) | A pipeline that prices an order | Steps, conditional flow, the context |
| [2. Create commands](tutorial/commands.html) | Injectable commands and a store | The command pattern and dependency injection |
| [3. Validate input](tutorial/validation.html) | Validation and HTTP problem responses | `ValidateAsync`, typed failures, `ToResult` |
| [4. Secure the commands](tutorial/security.html) | JWT authentication and claims checks | `RequireAuth`, and 401 and 403 responses |
| [5. Share middleware with profiles](tutorial/profiles.html) | Logging and claims checks in one place | Profiles and pipeline factories |
| [6. Add telemetry](tutorial/telemetry.html) | Traces and metrics | Middleware with OpenTelemetry |
| [7. Test the commands](tutorial/testing.html) | A test project | Test fixtures and command results |

## Before You Start

You need:

- The [.NET 10 SDK](https://dotnet.microsoft.com/download) or later.
- A tool that sends HTTP requests. The tutorial uses `curl` in a Bash shell.

You should know C# and the basics of ASP.NET Core minimal APIs. You do not need to have used pipelines before.

## Create the Project

Create an empty web project and add the core package:

```bash
dotnet new web -n OrderService
cd OrderService
dotnet add package Hyperbee.Pipeline
```

Continue with [part 1](tutorial/pipeline.html).
