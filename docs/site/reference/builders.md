---
title: Builder Reference
description: "Signatures and rules for Start, Create, Pipe, Call, PipeIf, CallIf, ForEach, Reduce, WaitAll, Cancel, and Build."
parent: Reference
nav_order: 1
---

# Builder Reference

**Namespace:** `Hyperbee.Pipeline`

Guide: [Building Pipelines](../syntax.html)

## Start a Pipeline

### Start

```cs
public static IPipelineStartBuilder<TStart, TStart> Start<TStart>();

public static IPipelineStartBuilder<Arg.Empty, Arg.Empty> Start();
```

Returns a builder that passes its input on. The overload without a type argument starts a pipeline that takes no input.

### Create and CreateProcedure

```cs
public static FunctionAsync<TStart, TOutput> Create<TStart, TOutput>(
    Func<IPipelineStartBuilder<TStart, TStart>, IPipelineBuilder<TStart, TOutput>> configure );

public static FunctionAsync<TStart, TOutput> Create<TStart, TOutput>(
    IPipelineMiddlewareProvider provider,
    Func<IPipelineStartBuilder<TStart, TStart>, IPipelineBuilder<TStart, TOutput>> configure );

public static ProcedureAsync<TStart> CreateProcedure<TStart, TOutput>(
    Func<IPipelineStartBuilder<TStart, TStart>, IPipelineBuilder<TStart, TOutput>> configure );

public static ProcedureAsync<TStart> CreateProcedure<TStart, TOutput>(
    IPipelineMiddlewareProvider provider,
    Func<IPipelineStartBuilder<TStart, TStart>, IPipelineBuilder<TStart, TOutput>> configure );
```

Configures and builds in one call. With a provider, its hooks are added before your steps, and its wraps after them. The provider may be
`null`. The function must return a builder. If it returns `null`, `Create` throws an `InvalidOperationException`.

## Statements

A statement runs one function. [Hooks](../middleware/hooks.html) surround it.

### Pipe and PipeAsync

```cs
public static IPipelineBuilder<TStart, TNext> Pipe<TStart, TOutput, TNext>(
    this IPipelineBuilder<TStart, TOutput> parent,
    Function<TOutput, TNext> next,
    string name,
    [CallerFilePath] string file = null,
    [CallerLineNumber] int line = 0 );

public static IPipelineBuilder<TStart, TNext> Pipe<TStart, TOutput, TNext>(
    this IPipelineBuilder<TStart, TOutput> parent,
    Function<TOutput, TNext> next,
    Action<IPipelineContext> config = null,
    [CallerArgumentExpression( nameof( next ) )] string expression = null,
    [CallerFilePath] string file = null,
    [CallerLineNumber] int line = 0 );

public static IPipelineBuilder<TStart, TNext> PipeAsync<TStart, TOutput, TNext>(
    this IPipelineBuilder<TStart, TOutput> parent,
    FunctionAsync<TOutput, TNext> next,
    string name,
    [CallerFilePath] string file = null,
    [CallerLineNumber] int line = 0 );

public static IPipelineBuilder<TStart, TNext> PipeAsync<TStart, TOutput, TNext>(
    this IPipelineBuilder<TStart, TOutput> parent,
    FunctionAsync<TOutput, TNext> next,
    Action<IPipelineContext> config = null,
    [CallerArgumentExpression( nameof( next ) )] string expression = null,
    [CallerFilePath] string file = null,
    [CallerLineNumber] int line = 0 );
```

Runs the function and passes its **result** to the next step.

### Call and CallAsync

```cs
public static IPipelineBuilder<TStart, TOutput> Call<TStart, TOutput>(
    this IPipelineBuilder<TStart, TOutput> parent,
    Procedure<TOutput> next,
    string name,
    [CallerFilePath] string file = null,
    [CallerLineNumber] int line = 0 );

public static IPipelineBuilder<TStart, TOutput> Call<TStart, TOutput>(
    this IPipelineBuilder<TStart, TOutput> parent,
    Procedure<TOutput> next,
    Action<IPipelineContext> config = null,
    [CallerArgumentExpression( nameof( next ) )] string expression = null,
    [CallerFilePath] string file = null,
    [CallerLineNumber] int line = 0 );

public static IPipelineBuilder<TStart, TOutput> CallAsync<TStart, TOutput>(
    this IPipelineBuilder<TStart, TOutput> parent,
    ProcedureAsync<TOutput> next,
    string name,
    [CallerFilePath] string file = null,
    [CallerLineNumber] int line = 0 );

public static IPipelineBuilder<TStart, TOutput> CallAsync<TStart, TOutput>(
    this IPipelineBuilder<TStart, TOutput> parent,
    ProcedureAsync<TOutput> next,
    Action<IPipelineContext> config = null,
    [CallerArgumentExpression( nameof( next ) )] string expression = null,
    [CallerFilePath] string file = null,
    [CallerLineNumber] int line = 0 );
```

Runs the function and passes its **input** to the next step.

### Common Parameters

| Parameter | Description |
| --------- | ----------- |
| `next` | The function to run. A lambda or a method |
| `name` | The name of the step, for middleware and logs. The default is the name of the method, or the text of the lambda |
| `config` | Changes the context before the step runs, such as `ctx => ctx.Name = "price"` |
| `expression`, `file`, `line` | Filled in by the compiler. They name the step and say where it was added. Leave them out |

## Commands as Steps

```cs
public static IPipelineBuilder<TStart, TNext> PipeAsync<TStart, TOutput, TNext>(
    this IPipelineBuilder<TStart, TOutput> parent,
    ICommandFunction<TOutput, TNext> command,
    string name );

public static IPipelineBuilder<TStart, TNext> PipeAsync<TStart, TOutput, TNext>(
    this IPipelineBuilder<TStart, TOutput> parent,
    ICommandFunction<TOutput, TNext> command,
    Action<IPipelineContext> config = null );

public static IPipelineBuilder<TStart, TOutput> CallAsync<TStart, TOutput>(
    this IPipelineBuilder<TStart, TOutput> parent,
    ICommandProcedure<TOutput> command,
    string name );

public static IPipelineBuilder<TStart, TOutput> CallAsync<TStart, TOutput>(
    this IPipelineBuilder<TStart, TOutput> parent,
    ICommandProcedure<TOutput> command,
    Action<IPipelineContext> config = null );

public static IPipelineBuilder<TStart, TNext> PipeIf<TStart, TOutput, TNext>(
    this IPipelineBuilder<TStart, TOutput> parent,
    Function<TOutput, bool> condition,
    ICommandFunction<TOutput, TNext> command );

public static IPipelineBuilder<TStart, TOutput> CallIf<TStart, TOutput>(
    this IPipelineBuilder<TStart, TOutput> parent,
    Function<TOutput, bool> condition,
    ICommandProcedure<TOutput> command );

public static IPipelineBuilder<TStart, TNext> PipeAsync<TStart, TOutput, TInput, TNext>(
    this IPipelineBuilder<TStart, TOutput> parent,
    ICommandFunction<TInput, TNext> command,
    Function<TOutput, TInput> selector,
    Action<IPipelineContext> config = null );

public static IPipelineBuilder<TStart, TOutput> CallAsync<TStart, TOutput, TInput>(
    this IPipelineBuilder<TStart, TOutput> parent,
    ICommandProcedure<TInput> command,
    Function<TOutput, TInput> selector,
    Action<IPipelineContext> config = null );
```

Runs a command as a step, on the context of the outer pipeline. `selector` makes the input of the command from the current value. See
[Composing Commands](../commands/composing.html).

## Child Pipelines

```cs
public static IPipelineBuilder<TStart, TNext> Pipe<TStart, TOutput, TNext>(
    this IPipelineBuilder<TStart, TOutput> parent,
    Func<IPipelineStartBuilder<TOutput, TOutput>, IPipelineBuilder<TOutput, TNext>> builder );

public static IPipelineBuilder<TStart, TNext> Pipe<TStart, TOutput, TNext>(
    this IPipelineBuilder<TStart, TOutput> parent,
    bool inheritMiddleware,
    Func<IPipelineStartBuilder<TOutput, TOutput>, IPipelineBuilder<TOutput, TNext>> builder );
```

```cs
public static IPipelineBuilder<TStart, TOutput> Call<TStart, TOutput>(
    this IPipelineBuilder<TStart, TOutput> parent,
    Func<IPipelineStartBuilder<TOutput, TOutput>, IPipelineBuilder> builder );

public static IPipelineBuilder<TStart, TOutput> Call<TStart, TOutput>(
    this IPipelineBuilder<TStart, TOutput> parent,
    bool inheritMiddleware,
    Func<IPipelineStartBuilder<TOutput, TOutput>, IPipelineBuilder> builder );
```

Adds the steps of a nested builder. `Pipe` passes on the result of the last one, and `Call` passes on the original value. See
[Child Pipelines](../child-pipeline.html).

`inheritMiddleware` is `true` by default: the hooks of the outer pipeline also surround the nested steps. It has the same meaning in every
method below.

## Conditions

```cs
public static IPipelineBuilder<TStart, TNext> PipeIf<TStart, TOutput, TNext>(
    this IPipelineBuilder<TStart, TOutput> parent,
    Function<TOutput, bool> condition,
    Func<IPipelineStartBuilder<TOutput, TOutput>, IPipelineBuilder<TOutput, TNext>> builder );

public static IPipelineBuilder<TStart, TNext> PipeIf<TStart, TOutput, TNext>(
    this IPipelineBuilder<TStart, TOutput> parent,
    Function<TOutput, bool> condition,
    bool inheritMiddleware,
    Func<IPipelineStartBuilder<TOutput, TOutput>, IPipelineBuilder<TOutput, TNext>> builder );
```

```cs
public static IPipelineBuilder<TStart, TOutput> CallIf<TStart, TOutput>(
    this IPipelineBuilder<TStart, TOutput> parent,
    Function<TOutput, bool> condition,
    Func<IPipelineStartBuilder<TOutput, TOutput>, IPipelineBuilder> builder );

public static IPipelineBuilder<TStart, TOutput> CallIf<TStart, TOutput>(
    this IPipelineBuilder<TStart, TOutput> parent,
    Function<TOutput, bool> condition,
    bool inheritMiddleware,
    Func<IPipelineStartBuilder<TOutput, TOutput>, IPipelineBuilder> builder );
```

Runs the nested steps when `condition` returns `true`. Otherwise the value continues unchanged.

:::caution
When `PipeIf` changes the type and the condition is `false`, the value is converted to the new type if possible. If not, the next step
gets the default of the type. See [Keep the type the same](../syntax/conditional-flow.html#keep-the-type-the-same).
:::

## Collections

### ForEach

```cs
public static ForEachBlockBuilderWrapper<TStart, TOutput> ForEach<TStart, TOutput>(
    this IPipelineBuilder<TStart, TOutput> parent );
```

```cs
public IPipelineBuilder<TStart, TOutput> Type<TElement>(
    Func<IPipelineStartBuilder<TElement, TElement>, IPipelineBuilder> builder );

public IPipelineBuilder<TStart, TOutput> Type<TElement>(
    bool inheritMiddleware,
    Func<IPipelineStartBuilder<TElement, TElement>, IPipelineBuilder> builder );
```

Runs the nested steps for each element, one after another, and passes on the original collection.

### Reduce

```cs
public static ReduceBlockBuilderWrapper<TStart, TOutput> Reduce<TStart, TOutput>(
    this IPipelineBuilder<TStart, TOutput> parent );
```

```cs
public IPipelineBuilder<TStart, TNext> Type<TElement, TNext>(
    Func<TNext, TNext, TNext> reducer,
    Func<IPipelineStartBuilder<TElement, TElement>, IPipelineBuilder<TElement, TNext>> builder );

public IPipelineBuilder<TStart, TNext> Type<TElement, TNext>(
    bool inheritMiddleware,
    Func<TNext, TNext, TNext> reducer,
    Func<IPipelineStartBuilder<TElement, TElement>, IPipelineBuilder<TElement, TNext>> builder );
```

Runs the nested steps for each element, one after another, and combines the results. `reducer` takes the total and the next result. The
total starts at `default( TNext )`.

For both, `TElement` must be the element type of the collection. See
[Match the element type](../syntax/collections.html#match-the-element-type).

## WaitAll

```cs
public static IPipelineBuilder<TStart, TNext> WaitAll<TStart, TOutput, TNext>(
    this IPipelineBuilder<TStart, TOutput> parent,
    Func<Builders<TOutput, TOutput>, Func<IPipelineStartBuilder<TOutput, TOutput>, IPipelineBuilder>[]> builders,
    WaitAllReducer<TOutput, TNext> reducer,
    Action<IPipelineContext> config = null );

public static IPipelineBuilder<TStart, TNext> WaitAll<TStart, TOutput, TNext>(
    this IPipelineBuilder<TStart, TOutput> parent,
    bool inheritMiddleware,
    Func<Builders<TOutput, TOutput>, Func<IPipelineStartBuilder<TOutput, TOutput>, IPipelineBuilder>[]> builders,
    WaitAllReducer<TOutput, TNext> reducer,
    Action<IPipelineContext> config = null );

public static IPipelineBuilder<TStart, TOutput> WaitAll<TStart, TOutput>(
    this IPipelineBuilder<TStart, TOutput> parent,
    Func<Builders<TOutput, TOutput>, Func<IPipelineStartBuilder<TOutput, TOutput>, IPipelineBuilder>[]> builders,
    Action<IPipelineContext> config = null );

public static IPipelineBuilder<TStart, TOutput> WaitAll<TStart, TOutput>(
    this IPipelineBuilder<TStart, TOutput> parent,
    bool inheritMiddleware,
    Func<Builders<TOutput, TOutput>, Func<IPipelineStartBuilder<TOutput, TOutput>, IPipelineBuilder>[]> builders,
    Action<IPipelineContext> config = null );
```

Runs the branches at the same time, each on a copy of the context. Without a reducer, the original value continues.

```cs
public delegate TOutput WaitAllReducer<in TStart, out TOutput>( IPipelineContext context, TStart input, WaitAllResult[] results );
```

`WaitAllResult` holds the `Result` and the `Context` of one branch. The results are in the order of the branches.

An error in a branch stays on the context of that branch. Check it in the reducer. See
[Handle errors in a branch](../syntax/parallel.html#handle-errors-in-a-branch).

## Cancel

```cs
public static IPipelineBuilder<TStart, TNext> CancelWith<TStart, TOutput, TNext>(
    this IPipelineBuilder<TStart, TOutput> pipeline,
    Func<IPipelineContext, TOutput, TNext> result );

public static IPipelineBuilder<TStart, TOutput> Cancel<TStart, TOutput>(
    this IPipelineBuilder<TStart, TOutput> pipeline );

public static IPipelineBuilder<TStart, TOutput> CancelIf<TStart, TOutput>(
    this IPipelineBuilder<TStart, TOutput> pipeline,
    Func<IPipelineContext, TOutput, bool> condition );
```

| Method | Ends the pipeline | With |
| ------ | ----------------- | ---- |
| `Cancel` | Always | The current value |
| `CancelIf` | When the condition is `true` | The current value |
| `CancelWith` | Always | The result of the function |

See [Cancellation](../syntax/cancellation.html).

## Finish

```cs
public interface IPipelineBuilder<in TStart, TOutput> : IPipelineFinalBuilder<TStart, TOutput>
{
}
```

| Method | Returns |
| ------ | ------- |
| `Build` | A function that returns the result of the last step |
| `BuildAsProcedure` | A function that returns no result |

The built function records exceptions on the context and does not throw them. See [Error Handling](../syntax/error-handling.html). It can be
run many times and at the same time, each run with a context of its own.

## Describe a Pipeline

```cs
public static IReadOnlyList<PipelineStep> GetSteps<TStart, TOutput>( this FunctionAsync<TStart, TOutput> pipeline );

public static IReadOnlyList<PipelineStep> GetSteps<TStart>( this ProcedureAsync<TStart> pipeline );

public static string Describe<TStart, TOutput>( this FunctionAsync<TStart, TOutput> pipeline );

public static string Describe<TStart>( this ProcedureAsync<TStart> pipeline );
```

`GetSteps` returns the steps of a built pipeline, and `Describe` returns them as text. Both are empty for a function that a builder did
not create. See [See the steps of a pipeline](../troubleshooting/debugging.html#see-the-steps-of-a-pipeline).

| `PipelineStep` | Type | Description |
| -------------- | ---- | ----------- |
| `Kind` | `string` | The method that added the step, such as `Pipe` or `Wrap`. A branch of `WaitAll` is a `Branch` |
| `Name` | `string` | The name of the step, or `null` for a block. A name that a configure action sets is not known until the step runs |
| `Location` | `string` | The file and line where the step was added, or `null` |
| `Steps` | `IReadOnlyList<PipelineStep>` | The steps inside this one |
