---
title: Your First Pipeline
description: "Build and run a pipeline in a console app, then add a condition, middleware, and error handling to it."
parent: Getting Started
nav_order: 2
---

# Your First Pipeline

This page takes about ten minutes. You build a pipeline that parses a list of numbers and adds them up, and then change it one
idea at a time.

## Create a Console App

```bash
dotnet new console -n FirstPipeline
cd FirstPipeline
dotnet add package Hyperbee.Pipeline
```

## Build and Run

Replace `Program.cs`:

```csharp
using Hyperbee.Pipeline;
using Hyperbee.Pipeline.Context;

var sum = PipelineFactory
    .Start<string>()
    .Pipe( ( ctx, text ) => text.Split( ',' ) )
    .Pipe( ( ctx, parts ) => parts.Select( int.Parse ).ToArray() )
    .Pipe( ( ctx, numbers ) => numbers.Sum() )
    .Build();

Console.WriteLine( await sum( new PipelineContext(), "1,2,3" ) ); // 6
```

Each `Pipe` receives the output of the step before it. The type changes along the way, from `string` to `string[]` to `int[]`
to `int`, and the compiler checks every connection.

`Build` returns a delegate, `FunctionAsync<string, int>`. Build it once and call it as often as you need.

## Add a Side Effect

`Call` runs code without changing the value:

```csharp
var sum = PipelineFactory
    .Start<string>()
    .Pipe( ( ctx, text ) => text.Split( ',' ) )
    .Call( ( ctx, parts ) => Console.WriteLine( $"{parts.Length} parts" ) )
    .Pipe( ( ctx, parts ) => parts.Sum( int.Parse ) )
    .Build();

Console.WriteLine( await sum( new PipelineContext(), "1,2,3" ) );
```

```text title="Output"
3 parts
6
```

## Await Something

Use `PipeAsync` and `CallAsync` for async steps. Pass the context's cancellation token on to whatever you await:

```csharp
var measure = PipelineFactory
    .Start<string>()
    .PipeAsync( async ( ctx, text ) =>
    {
        await Task.Delay( 10, ctx.CancellationToken );
        return text.Length;
    } )
    .Build();

Console.WriteLine( await measure( new PipelineContext(), "pipeline" ) ); // 8
```

## Handle a Failure

A built pipeline does not throw when a step fails. Look at the context to see what happened:

```csharp
var sum = PipelineFactory
    .Start<string>()
    .Pipe( ( ctx, text ) => text.Split( ',' ).Sum( int.Parse ) )
    .Build();

var context = new PipelineContext();
var result = await sum( context, "1,two,3" );

Console.WriteLine( result );                           // 0
Console.WriteLine( context.IsError );                  // True
Console.WriteLine( context.Exception.GetType().Name ); // FormatException
```

The result is `0` because that is the default value of `int`. Always check the context before you use a result, or call
`context.ThrowIfError()` to turn the recorded exception back into a thrown one.

## Add Middleware

A hook surrounds every step. This one prints what goes in and what comes out:

```csharp
var sum = PipelineFactory
    .Start<string>()
    .HookAsync( async ( ctx, arg, next ) =>
    {
        var result = await next( ctx, arg );
        Console.WriteLine( $"{ctx.Name}: {arg} -> {result}" );
        return result;
    } )
    .Pipe( ( ctx, text ) => text.Replace( ";", "," ), "normalize" )
    .Pipe( ( ctx, text ) => text.Split( ',' ).Sum( int.Parse ), "sum" )
    .Build();

await sum( new PipelineContext(), "1;2,3" );
Console.WriteLine( "done" );
```

```text title="Output"
normalize: 1;2,3 -> 1,2,3
sum: 1,2,3 -> 6
done
```

The second argument of `Pipe` names the step, so that middleware can report it.

## Next Steps

- [Core Concepts](concepts.html) explains the ideas you just used.
- The [tutorial](../tutorial.html) uses them in a web service.
- [Building Pipelines](../syntax.html) covers every kind of step.
