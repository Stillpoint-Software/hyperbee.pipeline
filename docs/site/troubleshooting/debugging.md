---
title: Debugging Pipelines
description: "Stop at each step of a pipeline, find the step that failed, and step into the library with a debugger."
parent: Troubleshooting
nav_order: 1
---

# Debugging Pipelines

The library calls your steps, so between two steps the debugger passes through code that is not yours. Put breakpoints where your code
runs, and let the debugger skip the rest.

## Stop at Every Step

A hook runs around each step. Add one to your own code, and set a breakpoint on the line that calls `next`:

```csharp
public static class DebugMiddleware
{
    public static IPipelineStartBuilder<TStart, TOutput> WithDebugHook<TStart, TOutput>(
        this IPipelineStartBuilder<TStart, TOutput> builder )
    {
        return builder.HookAsync( async ( context, argument, next ) =>
        {
            return await next( context, argument ); // set the breakpoint here
        } );
    }
}
```

```csharp
var pipeline = PipelineFactory
    .Start<string>()
    .WithDebugHook()
    .Pipe( ( ctx, text ) => int.Parse( text ) )
    .PipeAsync( async ( ctx, number ) =>
    {
        await Task.Delay( 10 );
        return number * 2;
    } )
    .Build();

Console.WriteLine( await pipeline( new PipelineContext(), "21" ) ); // 42
```

At the breakpoint:

| To | Use |
| -- | --- |
| Go into the step | Step Into (F11) |
| Go to the next step | Continue (F5) |
| See what the step receives | `argument` |
| See which step it is | `context.Name` and `context.Id` |

Prefer Continue to stepping when a step awaits. Stepping can lose its place at an `await` and run on to the end, but the breakpoint is hit
again at the next step.

### Stop at one step

Give the breakpoint a condition, such as `context.Name == "price"`. This works best when [your steps have names](../syntax/statements.html#name-a-step).

### Include injected commands

A command builds its own pipeline and keeps its own middleware, so the hook of the outer pipeline does not surround the steps inside it.
Add the hook to each command. If your commands share a [profile](../pipeline-profiles.html), add it there once.

## Stop Inside One Step

Set a breakpoint in the body of the lambda or the method. In a lambda on one line, place the cursor inside the lambda first. Otherwise the
breakpoint goes on the whole chain, which runs once, when the pipeline is built.

:::note
Building and running are separate. `CreatePipeline` runs the first time that a command is used, and it also builds the commands that you
compose. The steps run after that.
:::

## Find the Step that Failed

A failure does not reach your code as an exception, unless you ask for it. Two ways to see where it happened:

- Read `context.FailedStep` and `context.Exception` after the run. In a debugger, hovering over the context shows both.
- Have the debugger break when the exception is thrown. In Visual Studio, use the Exception Settings window. VS Code
  already does this with its default settings, because only library code catches the exception. Choose Continue to go on, or clear
  **User-Unhandled Exceptions** in the Breakpoints view.

See [Error Handling](../syntax/error-handling.html).

## See the Steps of a Pipeline

`Describe` returns the steps of a built pipeline as text, with the file and line where each one was added. For a composed command, it
shows the class that dependency injection supplied, and the steps inside it:

```csharp
public interface IPriceCommand : ICommandFunction<string, decimal>;

public class PriceCommand( IPipelineContextFactory factory, ILogger<PriceCommand> logger )
    : CommandFunction<string, decimal>( factory, logger ), IPriceCommand
{
    protected override FunctionAsync<string, decimal> CreatePipeline() => PipelineFactory
        .Start<string>()
        .Pipe( ( ctx, sku ) => sku.Length * 10m, "look-up" )
        .Pipe( ( ctx, price ) => price * 1.2m, "add-tax" )
        .Build();
}

public class QuoteService( IPriceCommand price, ILogger<QuoteService> logger )
{
    public FunctionAsync<string, string> CreatePipeline()
    {
        var pipeline = PipelineFactory
            .Start<string>()
            .Pipe( ( ctx, sku ) => sku.Trim(), "trim" )
            .PipeAsync( price )
            .Pipe( ( ctx, total ) => $"Total: {total}", "format" )
            .Build();

        logger.LogDebug( "Quote pipeline:\n{Steps}", pipeline.Describe() );

        return pipeline;
    }
}
```

```text title="Log"
Quote pipeline:
Pipe trim (QuoteService.cs:22)
Pipe PriceCommand
  Pipe look-up (QuoteService.cs:10)
  Pipe add-tax (QuoteService.cs:11)
Pipe format (QuoteService.cs:24)
```

`GetSteps` returns the same steps as objects. The tree is created when you ask for it, so a pipeline that you do not describe does not pay
for it.

In a debugger, expand a pipeline and look at `Steps`. In a command, look at `PipelineSteps` under the non-public members. It is empty
until the first run. To print the steps in the Debug Console of VS Code, enter `pipeline.Describe(),nq`.

## Skip the Library, or Step into It

Leave **Just My Code** on to skip the library. This works with the NuGet packages. If your solution references the library's projects,
build them in the `Release` configuration, or the debugger treats them as your code.

To step into the library, turn Just My Code off, and turn on Source Link and the NuGet.org symbol server in the debugger's settings. The
debugger then downloads the matching source. Versions before 3.5.0 have no symbols.

In VS Code, set these in your configuration in `launch.json`. Source Link is already on:

```json
"justMyCode": false,
"symbolOptions": { "searchNuGetOrgSymbolServer": true }
```
