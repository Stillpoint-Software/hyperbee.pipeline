# Hyperbee.Pipeline

`Hyperbee.Pipeline` builds composable async pipelines in .NET. You chain typed steps with a fluent API, add middleware such as logging,
retries, or transactions, and run the result as one async function.

```
dotnet add package Hyperbee.Pipeline
```

```csharp
using Hyperbee.Pipeline;
using Hyperbee.Pipeline.Context;

var greet = PipelineFactory
    .Start<string>()
    .Pipe( ( ctx, name ) => name.Trim() )
    .PipeIf( ( ctx, name ) => name.Length == 0, builder => builder
        .Pipe( ( ctx, name ) => "stranger" )
    )
    .Pipe( ( ctx, name ) => $"Hello {name}!" )
    .Build();

Console.WriteLine( await greet( new PipelineContext(), " Ada " ) ); // Hello Ada!
Console.WriteLine( await greet( new PipelineContext(), " " ) );     // Hello stranger!
```

Targets `net11.0`, `net10.0`, and `netstandard2.1`. MIT licensed. [Read the documentation](https://stillpoint-software.github.io/hyperbee.pipeline/).

## When to use it

**Use Hyperbee.Pipeline when:**

- An operation has several async steps, and you want to test and reuse them separately.
- Many operations need the same logging, transactions, validation, or claims checks.
- You want failures and cancellation recorded on a context, and mapped to HTTP responses in one place.
- You want retries, timeouts, or transactions around a group of steps. Write a wrap, or put a
  [Polly](https://www.pollydocs.org/) resilience pipeline in one: see [Retries and Timeouts](https://stillpoint-software.github.io/hyperbee.pipeline/middleware/resilience.html).

## Use it with AI agents

Install the skill, so that your coding agent divides pipelines into clean steps and reusable middleware:

```
npx skills add Stillpoint-Software/hyperbee.pipeline
```

See [Use with AI Agents](https://stillpoint-software.github.io/hyperbee.pipeline/getting-started/ai-agents.html) for other ways.

## What is included

A pipeline is a sequence of steps where the output of one step is the input of the next.
Hyperbee pipelines are composable, reusable, and easy to test. They are designed to be used in a variety of scenarios, such 
as data processing, message handling, and workflow automation.

Some key features are:

- Middleware
- Hooks and Wraps
- Middleware providers for cross-cutting concerns
- Conditional flows
- Loops
- Parallel processing
- Dependency injection
- Early returns and cancellation
- Child pipelines
- Declarative and imperative validation, with a FluentValidation adapter
- Command pattern with assembly scanning and DI registration
- ASP.NET Core integration with RFC 7807 result mapping (`ToResult()`)

## Why Use Pipelines

Pipelines provide a structured approach to managing complex processes, promoting [SOLID](https://en.wikipedia.org/wiki/SOLID)
principles, including Inversion of Control (IoC) and Separation of Concerns (SoC). They enable composability, making it easier
to build, test, and maintain your code. By extending the benefits of middleware and request-response pipelines throughout your 
application, you achieve greater modularity, scalability, and flexibility. This is particularly important in domains that demand
compliance, auditing, strong identity and role management, or high-security standards—where clear boundaries and responsibilities
are essential. Hyperbee.Pipeline ensures that the advantages of pipelines and middleware are not abandoned at the controller
implementation, addressing a common gap in many frameworks. By using a functional approach, Hyperbee.Pipeline ensures that your
pipelines are not only robust and maintainable but also highly adaptable to changing requirements.

## Building and Executing Pipelines

Pipelines are built using `PipelineFactory`. Once built, a pipeline is just an async function that takes a `PipelineContext` and 
an optional input value as parameters, and returns a result. 

```csharp
    var command = PipelineFactory
        .Start<string>()
        .Pipe( ( ctx, arg ) => $"hello {arg}" )
        .Build();

    var result = await command( new PipelineContext(), "pipeline" );

    Assert.AreEqual( "hello pipeline", result );
```

## Dependency Injection

Sometimes Pipelines and Pipeline middleware need access to specific container services. This can be
accomplished by registering services with the `PipelineContextFactory`. This can be done through
DI configuration, or manually through `PipelineContextFactory.CreateFactory` if you are not using DI.

Pipelines manage dependencies with a specialized container. This allows the implementor to control
the services that are exposed through the pipeline. If you want to expose all application
services then you can call `AddPipeline` and pass `includeAllServices: true`. 

Register pipelines with DI and provide Pipeline dependencies using the application container.

```csharp
services.AddPipeline( includeAllServices: true );
```

Register Pipelines with DI and provide Pipeline dependencies using a specialized container.

```csharp
services.AddPipeline( (factoryServices, rootProvider) =>
{
    factoryServices.AddTransient<IThing, Thing>();
    factoryServices.ProxyService<IPrincipalProvider>( rootProvider ); // pull from root container
} );
```

## Middleware Providers

Use `IPipelineMiddlewareProvider` to define cross-cutting middleware (logging, error mapping, etc.) in
one place and inject it via DI. The `PipelineFactory.Create` convenience method applies hooks and wraps
automatically:

```csharp
var command = PipelineFactory.Create<string, string>( middlewareProvider, builder =>
    builder
        .Pipe( ( ctx, arg ) => $"hello {arg}" )
        .Pipe( ( ctx, arg ) => $"{arg}!" )
);
```

For explicit control, use `UseHooks` and `UseWraps` builder extensions. See the
[Middleware documentation](https://stillpoint-software.github.io/hyperbee.pipeline/middleware.html)
for details.

## Pipeline Profiles

Use a `PipelineProfile` to define the middleware for a kind of command (HTTP, database, etc.), and a pipeline factory to
combine the profiles that a command needs. Commands inject the factory and only define their own steps. You write the
profiles for your application; the ones here are examples:

```csharp
public class HttpPipelineFactory( HttpProfile http, DefaultProfile common )
    : ComposedPipelineFactory( http, common ), IHttpPipelineFactory;

// in a command
return pipelines.Create<string, Rate>( builder =>
    builder
        .PipeAsync( GetRateAsync )
);
```

The factory adds the middleware from each profile around the steps. This is equivalent to:

```csharp
return PipelineFactory
    .Start<string>()
    .WithLogging()      // from DefaultProfile
    .PipeAsync( GetRateAsync )
    .WithRetry( 3 )     // from HttpProfile
    .WithTiming()       // from DefaultProfile
    .Build();
```

See the [Pipeline Profiles documentation](https://stillpoint-software.github.io/hyperbee.pipeline/pipeline-profiles.html)
for details.

## Pipeline of Pipelines

The `PipelineFactory` library allows you to use pipelines together. Since pipelines are just functions, they can be used 
as input to other pipelines. This allows you to create complex data processing flows by reusing and chaining together
multiple pipelines.

Here's an example of how to use pipelines together:

```csharp
var pipeline2 = PipelineFactory
    .Start<string>()
    .Pipe( ( ctx, arg ) => $"{arg} again!" )
    .Build();

var pipeline1 = PipelineFactory
    .Start<string>()
    .Pipe( ( ctx, arg ) => $"hello {arg}" )
    .PipeAsync( pipeline2 )
    .Build();

var result = await pipeline1( new PipelineContext(), "you" );

Assert.AreEqual( "hello you again!", result );
```

## Conditional Flow and Advanced Features

The `PipelineFactory` library provides a variety of builders that allow you to customize the behavior of your pipelines. 
These methods provide powerful functionality for manipulating data as it passes through the pipeline.

- Functions
- Procedures
- Conditional Flow
- Iterators
- Reduce
- Parallel execution

## Validation and Error Handling

Pipelines validate their inputs declaratively, and commands surface failure state as data —
a command returns a result plus diagnostics instead of throwing:

```csharp
var pipeline = PipelineFactory
    .Start<CreateUserRequest>()
    .ValidateAsync()                        // FluentValidation or custom validators
    .PipeAsync( ( ctx, request ) => CreateUser( request ) )
    .Build();
```

Project the diagnostics at your boundary: `ToResult()` maps validation failures to RFC 7807
responses (422/404/403/401) at the HTTP edge, while `context.ThrowIfError()` and
`context.ThrowIfInvalid()` surface errors and validation failures to in-process callers. See the
[Validation documentation](https://stillpoint-software.github.io/hyperbee.pipeline/validation.html)
for details.

## Packages

| Package | Description |
|---------|-------------|
| `Hyperbee.Pipeline` | Core pipeline builders, commands, middleware, and context |
| `Hyperbee.Pipeline.Validation` | Framework-agnostic validation: `ValidateAsync`, failure types, `ThrowIfInvalid` |
| `Hyperbee.Pipeline.Validation.FluentValidation` | FluentValidation adapter with assembly scanning |
| `Hyperbee.Pipeline.AspNetCore` | `ToResult()` command-result mapping for minimal APIs, with customizable `ResultMapper` |
| `Hyperbee.Pipeline.Auth` | Claims-based pipeline steps (`WithAuth`, `RequireAuth`, `PipeIfClaim`) |
| `Hyperbee.Pipeline.Caching` | Memory and distributed cache pipeline steps |
| `Hyperbee.Pipeline.TestHelpers` | Test fixtures and `CommandResult` helpers |

## Target frameworks

| Package | Targets |
|---------|---------|
| `Hyperbee.Pipeline`, `.Validation`, `.Validation.FluentValidation`, `.Caching`, `.TestHelpers` | `net11.0`, `net10.0`, `netstandard2.1` |
| `Hyperbee.Pipeline.AspNetCore`, `.Auth` | `net11.0`, `net10.0`, `net9.0`, `net8.0` |

`net8.0` and `net9.0` reached end of support on 2026-11-10. For the five core packages,
`netstandard2.1` is the compatibility floor, so a `net8.0` or `net9.0` project resolves that
asset. `Hyperbee.Pipeline.AspNetCore` and `Hyperbee.Pipeline.Auth` are the exception: their
`FrameworkReference` on `Microsoft.AspNetCore.App` resolves only for a runtime target, so they
ship `net9.0` and `net8.0` instead.

On `netstandard2.1`, `Hyperbee.Pipeline.Validation.FluentValidation` and
`Hyperbee.Pipeline.TestHelpers` depend on FluentValidation 11.12, the last release line with a
`netstandard2.1` asset; `net10.0` and `net11.0` use FluentValidation 12. A `net8.0` application
may still reference FluentValidation 12 itself.

### Upgrading from 2.x

3.0 replaces the `net8.0` and `net9.0` assets of the five packages above with `netstandard2.1`.
Applications rebuild against it without source changes. A library that was compiled against a
2.x `net8.0` asset and sets an `init` property, for example
`new PipelineContext { HaltOnError = false }`, throws `MissingMethodException` until it is
rebuilt against 3.0.

Building this repository requires the .NET 11 SDK; the older targeting packs come from NuGet.

## Credits

Hyperbee.Pipeline is built upon the great work of several open-source projects. Special thanks to:

- [Starlight](https://starlight.astro.build/) for the documentation theme.

## Contributing

We welcome contributions! Please see our [Contributing Guide](https://github.com/Stillpoint-Software/.github/blob/main/.github/CONTRIBUTING.md) 
for more details.


# Status

| Branch     | Action                                                                                                                                                                                                                      |
|------------|-----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| `main`     | [![Build status](https://github.com/Stillpoint-Software/Hyperbee.Pipeline/actions/workflows/manage_package.yml/badge.svg?event=release)](https://github.com/Stillpoint-Software/Hyperbee.Pipeline/actions/workflows/manage_package.yml)                 |
