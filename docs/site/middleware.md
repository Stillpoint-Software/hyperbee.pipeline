---
layout: default
title: Middleware
nav_order: 5
---

# Middleware

## Extending Pipelines

The preferred way to add new pipeline steps or behaviors is by writing extension methods. This approach is simple, type-safe, and leverages C#'s strengths. Only create a new binder if you need to introduce a fundamentally new control flow or block structure.

See [Extending Pipelines](extending.md) for best practices and examples.

Pipelines support custom middleware. Custom middleware can be created by implementing an extension method that uses a `Hook` or `Wrap` builder.

## Middleware Syntax

| Method | Description                                       |
| ------ | ------------------------------------------------- |
| Hook   | Applies middleware to each step in the pipeline.  |
| Wrap   | Wraps the middleware around the preceeding steps. |

## Hook

`Hooks` are middleware that surround individual pipeline actions. The `Hook` and `HookAsync` methods allow you to add a hook that is called
for every statement in the pipeline. This hook takes the current context, the current argument, and a delegate to the next part of the
pipeline. It can manipulate the argument before and after calling the next part of the pipeline.

Here's an example of how to use `HookAsync` with an inline lambda:

```csharp
var command = PipelineFactory
    .Start<string>()
    .HookAsync( async ( ctx, arg, next ) => await next( ctx, arg + "[" ) + "]" )
    .Pipe( ( ctx, arg ) => arg + "1" )
    .Pipe( ( ctx, arg ) => arg + "2" )
    .Build();

var result = await command( new PipelineContext() );

Assert.AreEqual( "[1][2]", result );
```

### Example

Example of a `hook` middleware that surrounds each step. Hooks must be constrained to only be available at the start
of the pipeline. This is accomplished be extending `IPipelineStartBuilder<TStart, TOutput>`.

#### Definition:

```csharp
public static class PipelineMiddleware
{
    public static IPipelineStartBuilder<TStart, TOutput> WithLogging<TStart, TOutput>( this IPipelineStartBuilder<TStart, TOutput> builder )
    {
        return builder.HookAsync( async ( context, argument, next ) =>
        {
            Console.WriteLine( $"[{context.Id:D2}] begin with (arg = {argument})" );

            var result = await next( context, argument );

            Console.WriteLine( $"[{context.Id:D2}] end with (result = {result})" );

            return result;
        } );
    }
}
```

#### Usage:

```csharp
var command = PipelineFactory
    .Start<string>()
    .WithLogging()
    .Pipe((ctx, arg) => $"hello {arg}" )
    .Pipe((ctx, arg) => $"{arg}, again!")
    .Build();

var result = await command( new PipelineContext(), "hook" );
```

_output:_

```
[02] begin (arg = hook)
[02] end (result = hello hook)
[03] begin (arg = hello hook)
[03] end (result = hello hook, again!)
```

The `WithLogging` hooked into the beginning and end of each pipeline step with the `next` method being the individual action(s).

## Wraps

`Wraps` are middleware that surround a group of pipeline actions. The `Wrap` and `WrapAsync` method allows you to wrap a part of the
pipeline. This is useful when you want to apply a transformation to only a part of the pipeline.

Here's an example of how to use `WrapAsync`:

```csharp
var command = PipelineFactory
    .Start<string>()
    .Pipe( ( ctx, arg ) => arg + "1" )
    .Pipe( ( ctx, arg ) => arg + "2" )
    .WrapAsync( async ( ctx, arg, next ) => await next( ctx, arg + "{" ) + "}" )
    .Pipe( ( ctx, arg ) => arg + "3" )
    .Build();

var result = await command( new PipelineContext() );

Assert.AreEqual( "{12}3", result );
```

### Example

Example of a `wrap` middleware that surrounds a block of steps. Create `Wrap` middleware by extending `IPipelineBuilder<TStart, TOutput>`.

```csharp
public static class PipelineMiddleware
{
    public static IPipelineBuilder<TStart, TOutput> WithTransaction<TStart, TOutput>( this IPipelineBuilder<TStart, TOutput> builder )
    {
        return builder.WrapAsync( async ( context, argument, next ) =>
        {
            Console.WriteLine( $"[{context.Id:D2}] begin transaction (name = '{context.Name}')" );

            var result = await next( context, argument );

            Console.WriteLine( $"[{context.Id:D2}] end transaction (name = '{context.Name}')" );

            return result;
        }, "T" );
    }
}
```

#### Usage:

```csharp
var command = PipelineFactory
    .Start<string>()
    .Pipe((ctx, arg) => $"hello {arg}")
    .Pipe((ctx, arg) => $"{arg}, again!")
    .WithTransaction()
    .Build();

var result = await command(new PipelineContext(), "wrap");

Assert.AreEqual("hello wrap, again!", result);
```

_output:_

```
[02] begin transaction (name = 'T')
[02] end transaction (name = 'T')
```

The `WithTransaction` wrapped all the pipeline steps and was only executed at the beginning and and of the command with the
`next` method being the entire group of actions.

## Composition

Because of the way pipeline are composed it is possible for middleware to be additive or appear to override previous middleware.

### Example

In this example of a `hook` the pipeline logs the current user.

```csharp
public static class PipelineMiddleware
{
    public static IPipelineStartBuilder<TStart, TOutput> WithUser<TStart, TOutput>( this IPipelineStartBuilder<TStart, TOutput> builder, string user )
    {
        return builder.HookAsync( async ( context, argument, next ) =>
        {
            Console.WriteLine( $"[{context.Id:D2}] begin (user = '{user}') (arg = {argument})" );

            var result = await next( context, argument );

            Console.WriteLine( $"[{context.Id:D2}] end (result = {result})" );

            return result;
        } );
    }
}
```

#### Usage:

```csharp
var command = PipelineFactory
    .Start<int>()
    .WithUser("bob")
    .WithUser("jim")
    .Pipe((ctx, arg) => $"input: {++arg}")
    .Build();

var result = await command(new PipelineContext(), 1);
```

_output:_

```
[02] begin (user = 'jim') (arg = 1)
[02] begin (user = 'bob') (arg = 1)
[02] end (result = input: 1)
[02] end (result = input: 1)
```

:warning: In this case both hooks are executed from the inside out (which appears as reverse order) before the main pipe step.

#### Usage with child pipeline:

```csharp
var command = PipelineFactory
    .Start<int>()
    .WithUser("bob")
    .Pipe((ctx, arg) => ++arg)
    .PipeIf((ctx, arg) => arg == 2,
        inheritMiddleware: false,
        builder => builder
            .WithUser("jim")
            .Pipe((ctx, arg) => $"hello {++arg}")
    )
    .Pipe((ctx, arg) => $"{arg}, again!")
    .Build();

var result = await command(new PipelineContext(), 1);
```

_output:_

```
[02] begin (user = 'bob') (arg = 1)
[02] end (result = 2)
[03] begin (user = 'jim') (arg = 2)
[03] end (result = hello 3)
[04] begin (user = 'bob') (arg = hello 3)
[04] end (result = hello 3, again!)
```

:warning: In this case because the child pipeline does not inherit the parent middleware only the one "jim" hook wraps the `$"hello {++arg}"` step.

## Middleware Provider

When you have cross-cutting middleware concerns (logging, error mapping, etc.) that need to be applied
consistently across many pipelines, you can use `IPipelineMiddlewareProvider` to define them in one place
and inject them via DI.

### Defining a Provider

Implement the `IPipelineMiddlewareProvider` interface to supply hooks and wraps:

```csharp
public class MyMiddlewareProvider : IPipelineMiddlewareProvider
{
    private readonly ILogger _logger;

    public MyMiddlewareProvider( ILogger<MyMiddlewareProvider> logger )
    {
        _logger = logger;
    }

    public IEnumerable<MiddlewareAsync<object, object>> Hooks =>
    [
        async ( context, argument, next ) =>
        {
            _logger.LogDebug( "Step {Id} begin with {Arg}", context.Id, argument );
            var result = await next( context, argument );
            _logger.LogDebug( "Step {Id} end with {Result}", context.Id, result );
            return result;
        }
    ];

    public IEnumerable<MiddlewareAsync<object, object>> Wraps =>
    [
        async ( context, argument, next ) =>
        {
            using var scope = _logger.BeginScope( "Pipeline" );
            return await next( context, argument );
        }
    ];
}
```

Register the provider with DI:

```csharp
services.AddSingleton<IPipelineMiddlewareProvider, MyMiddlewareProvider>();
```

### Using UseHooks and UseWraps

For explicit control, use the `UseHooks` and `UseWraps` extension methods to apply the provider's
middleware at specific points in the pipeline:

```csharp
var command = PipelineFactory
    .Start<string>()
    .UseHooks( provider )                    // apply hooks from the provider
    .Pipe( ( ctx, arg ) => $"hello {arg}" )
    .Pipe( ( ctx, arg ) => $"{arg}!" )
    .UseWraps( provider )                    // apply wraps from the provider
    .Build();
```

### Using PipelineFactory.Create

For the common case, use the `PipelineFactory.Create` convenience method. It applies hooks after
`Start` and wraps before `Build` automatically:

```csharp
var command = PipelineFactory.Create<string, string>( provider, builder =>
    builder
        .Pipe( ( ctx, arg ) => $"hello {arg}" )
        .Pipe( ( ctx, arg ) => $"{arg}!" )
);
```

This is equivalent to calling `Start`, `UseHooks`, your pipeline steps, `UseWraps`, and `Build`
manually. The `Create` method is especially useful when many commands share the same provider,
as it reduces boilerplate and ensures consistent middleware application.

See [Commands](command-pattern.md) for an example of using `Create` inside a command class.

## Pipeline Profiles

A middleware provider applies one set of object-typed middleware. When commands need different
combinations of concerns, or you want to reuse typed `With*` builder extensions, use pipeline profiles
and an injected factory. Both approaches are supported and can be used side by side.

### Defining Profiles

A `PipelineProfile` covers one concern. Override `OnStart` to add hooks and `OnBuild` to add wraps:

```csharp
public class LoggingProfile : PipelineProfile
{
    public override IPipelineStartBuilder<TStart, TStart> OnStart<TStart>(
        IPipelineStartBuilder<TStart, TStart> builder ) => builder.WithLogging();
}

public class DbProfile( IUnitOfWork unitOfWork ) : PipelineProfile
{
    public override IPipelineBuilder<TStart, TOutput> OnBuild<TStart, TOutput>(
        IPipelineBuilder<TStart, TOutput> builder ) => builder.WithTransaction( unitOfWork );
}
```

### Composing Profiles

Define a factory for each pattern your commands need. The first profile is the outermost:

```csharp
public interface IWritePipelineFactory : IPipelineFactory;

public class WritePipelineFactory( LoggingProfile logging, EventingProfile eventing, DbProfile db )
    : ComposedPipelineFactory( logging, eventing, db ), IWritePipelineFactory;
```

Here events are published after the transaction commits, because `eventing` is outside `db`.

The order applies among hooks and among wraps. Hooks always run inside wraps, because hooks surround
each step and wraps surround the whole pipeline.

### Using a Factory

```csharp
protected override FunctionAsync<CreateOrder, Order> CreatePipeline() =>
    _pipelines.Create<CreateOrder, Order>( builder => builder
        .Pipe( BuildOrder )
        .CallAsync( SaveOrderAsync )
    );
```

Use `CreateProcedure` for a `CommandProcedure`. See [Dependency Injection](dependency-injection.md#pipeline-profiles)
for registration and per-environment profiles.

### Writing Transaction Middleware

:warning: Cancellation, validation failures, and errors in a composed command do not throw through a wrap.
Check `context.Success` before committing:

```csharp
public static IPipelineBuilder<TStart, TOutput> WithTransaction<TStart, TOutput>(
    this IPipelineBuilder<TStart, TOutput> builder, IUnitOfWork unitOfWork )
{
    return builder.WrapAsync( async ( context, argument, next ) =>
    {
        await using var transaction = await unitOfWork.BeginAsync( context.CancellationToken ); // rolls back on dispose

        var result = await next( context, argument );

        if ( context.Success )
            await transaction.CommitAsync( context.CancellationToken );

        return result;
    } );
}
```

:warning: A composed command applies its own profiles, so a write command that composes another write
command begins two transactions. If your data layer does not support nesting, join the open transaction instead.

### Using a Middleware Provider in a Profile

An existing provider can be used as a profile:

```csharp
public class ProviderProfile( IPipelineMiddlewareProvider provider ) : PipelineProfile
{
    public override IPipelineStartBuilder<TStart, TStart> OnStart<TStart>(
        IPipelineStartBuilder<TStart, TStart> builder ) => builder.UseHooks( provider );

    public override IPipelineBuilder<TStart, TOutput> OnBuild<TStart, TOutput>(
        IPipelineBuilder<TStart, TOutput> builder ) => builder.UseWraps( provider );
}
```
