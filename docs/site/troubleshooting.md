---
title: Troubleshooting
description: "Find the cause of common problems: null results, middleware that does not run, missing services, and cache surprises."
nav_order: 16
---

# Troubleshooting

To follow a pipeline step by step in the debugger, see [Debugging Pipelines](troubleshooting/debugging.html).

## Results

### The result is null, and there is no exception

The pipeline caught it. Look at the context:

```csharp
var pipeline = PipelineFactory
    .Start<string>()
    .Pipe( ( ctx, text ) => int.Parse( text ) )
    .Pipe( ( ctx, number ) => $"Number {number}" )
    .Build();

var context = new PipelineContext();
var result = await pipeline( context, "abc" );

Console.WriteLine( result is null );                // True
Console.WriteLine( context.IsError );               // True
Console.WriteLine( context.Exception.GetType() );   // System.FormatException
Console.WriteLine( context.FailedStep );            // ( ctx, text ) => int.Parse( text )
```

Call `context.ThrowIfError()` to throw it. If there is no exception, check `context.IsCanceled` and `context.IsValid()`. See
[Error Handling](syntax/error-handling.html).

### A branch of WaitAll fails, and nobody notices

Errors stay on the context of the branch. Check them in the reducer. See
[Handle errors in a branch](syntax/parallel.html#handle-errors-in-a-branch).

### ForEach or Reduce does nothing

The type argument does not match the elements of the collection. See
[Match the element type](syntax/collections.html#match-the-element-type).

### The next step gets a default value after PipeIf

The condition was `false`, and `PipeIf` changes the type. See
[Keep the type the same](syntax/conditional-flow.html#keep-the-type-the-same).

### Every run fails after one failure

The context is being reused. A context keeps its exception. Create one for each run.

## Middleware

### The hook does not compile

Hooks go before the first step. After a step, the builder no longer offers `HookAsync`. An extension method that adds a hook must also
return `IPipelineStartBuilder`.

### The wrap does not cover a step

A wrap surrounds only the steps before it. Move it to the end.

### Middleware runs in the wrong order

The last one that you add is the outermost. See [Middleware Order](middleware/ordering.html).

### Middleware does not run in a composed command

A command keeps its own middleware and does not take that of the outer pipeline. Build both with the same
[profile factory](pipeline-profiles.html).

### Failures are counted as successes

After `next` returns, check the context. Most failures do not throw. See
[Report the outcome correctly](telemetry.html#report-the-outcome-correctly).

## Services

### context.ServiceProvider is null

`AddPipeline()` gives the context no services by default. Use `AddPipeline( includeAllServices: true )`, or choose them. See
[Choose what the context can resolve](dependency-injection.html#choose-what-the-context-can-resolve).

### Cannot resolve a scoped service from the root provider

The context resolves from the provider of the application, not from that of the request. Take scoped services in the constructor of the
command. For validators, use the `Singleton` lifetime. See [Lifetimes](dependency-injection.html#lifetimes) and
[Validator lifetimes](validation/fluentvalidation.html#validator-lifetimes).

### The second test uses the services of the first

The context factory is one per process. See [Integration tests](testing/integration-tests.html).

### "AsyncLocal context not found or mismatched"

The test fixture was created in an awaited method, or a test created two. See [Test a command](testing.html#test-a-command).

## Validation

### No validator registered for type …

Register a validator for exactly the type that the pipeline holds at that point. A validator for the pipeline's input does not apply after a
`Pipe` that changes the type.

### 'IValidatorProvider' not registered in service provider

Call `AddPipelineValidation`, and make the services available to the context. See
[Make the validators available](validation/fluentvalidation.html#make-the-validators-available).

### A null value passes validation

Validation skips `null`. Check for it yourself.

## Security

### A signed-in user gets a 401

Without an authentication type, an identity does not count as signed in. In your own code and in tests, pass one:
`new ClaimsIdentity( claims, authenticationType: "Test" )`.

### A cached result reaches a user who may not see it

The cache is outside the check. Use `RequireAuth`. See [Cache after the check](security/hardening.html#cache-after-the-check).

## Caching

### The cache never hits

- The key is an object of a class, and two objects are never equal. [Set a key](caching.html#always-set-the-key).
- `IMemoryCache` or `IDistributedCache` is not available to the context. Look for a warning in the log.

### A caller gets the value of another

Either the key does not contain everything that the result depends on, or the options function changes the options that it receives. See
[Return new options](caching.html#return-new-options).

## ASP.NET Core

### A successful call returns 404

The result is `null`. Return a value, use `WithNoContent`, or handle `null` in the content selector. See
[Results](aspnetcore/results.html).

### My result mapper is not used

Pass it to `ToResult( mapper )`. Registering it is not enough. See [Result Mapper](aspnetcore/result-mapper.html#for-all-endpoints).

### A canceled pipeline returns 200

Stopping early is not a failure. To report one, use `FailAfter`. See [Early returns](aspnetcore/results.html#early-returns).

## In This Section

- [Debugging Pipelines](troubleshooting/debugging.html): stop at each step, find the step that failed, and step into the library.

## Still Stuck?

[Open an issue](https://github.com/Stillpoint-Software/hyperbee.pipeline/issues) with the version of the package, and the smallest pipeline
that shows the problem.
