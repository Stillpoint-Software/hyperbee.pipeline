---
title: Collections
description: "Run a child pipeline for each element of a collection with ForEach, and combine the results with Reduce."
parent: Building Pipelines
nav_order: 3
---

# Collections

When the current value is a collection, `ForEach` and `Reduce` run a child pipeline for each element, one after the other.
Both name their types in a call to `Type`, because the compiler cannot infer the element type.

## ForEach

`ForEach` runs the child pipeline for its side effects. The value of the outer pipeline is still the collection:

```csharp
var pack = PipelineFactory
    .Start<string>()
    .Pipe( ( ctx, arg ) => arg.Split( ' ' ) )
    .ForEach().Type<string>( builder => builder
        .Pipe( ( ctx, sku ) => sku.ToUpper() )
        .Call( ( ctx, sku ) => Console.WriteLine( $"Packed {sku}" ) )
    )
    .Pipe( ( ctx, skus ) => $"{skus.Length} items" )
    .Build();

Console.WriteLine( await pack( new PipelineContext(), "a1 b2" ) );
```

```text title="Output"
Packed A1
Packed B2
2 items
```

To transform the elements into a new collection, use `Pipe` with LINQ. For async work on each element, use `Reduce`, or
`Task.WhenAll` in a `PipeAsync` step.

## Reduce

`Reduce` combines the results of the child pipeline into one value. `Type<TElement, TNext>` names the element type and the
result type. The first argument is the reducer, which receives the total so far and the next result:

```csharp
var total = PipelineFactory
    .Start<string>()
    .Pipe( ( ctx, arg ) => arg.Split( ' ' ) )
    .Reduce().Type<string, int>( ( sum, next ) => sum + next, builder => builder
        .Pipe( ( ctx, arg ) => int.Parse( arg ) + 10 )
    )
    .Build();

Console.WriteLine( await total( new PipelineContext(), "1 2 3" ) ); // 36
```

### The Total Starts at the Default Value

The reducer also runs for the first element, with `default( TNext )` as the total. That is right for a sum, but not for a
product or a minimum. For those, handle the start in the reducer, or use a nullable result:

```csharp
var minimum = PipelineFactory
    .Start<int[]>()
    .Reduce().Type<int, int?>( ( min, next ) => min is null || next < min ? next : min, builder => builder
        .Pipe( ( ctx, arg ) => (int?) arg )
    )
    .Build();

Console.WriteLine( await minimum( new PipelineContext(), [7, 3, 5] ) ); // 3
```

## Stop Partway

Both methods check for cancellation before each element. When a step cancels the context, the loop ends, and so does the outer
pipeline:

```csharp
var search = PipelineFactory
    .Start<string[]>()
    .ForEach().Type<string>( builder => builder
        .Call( ( ctx, name ) => Console.WriteLine( $"Checking {name}" ) )
        .Call( ( ctx, name ) =>
        {
            if ( name == "b" )
                ctx.CancelAfter();
        } )
    )
    .Call( ( ctx, names ) => Console.WriteLine( "Never reached" ) )
    .Build();

var context = new PipelineContext();
await search( context, ["a", "b", "c"] );

Console.WriteLine( $"Canceled: {context.IsCanceled}" );
```

```text title="Output"
Checking a
Checking b
Canceled: True
```

An exception in the child pipeline also ends the loop, and halts the outer pipeline.

## Match the Element Type

The value must implement `IEnumerable<TElement>`. When it does not, for example because the value is an `int[]` and you
wrote `Type<string>`, the loop runs zero times. There is no compiler error and no exception, so check the type first when a
loop seems to do nothing.
