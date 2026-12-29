---
title: Transactions
description: "Run steps in a transaction with a wrap that commits only when the pipeline succeeded, and avoid nested and partial commits."
parent: Middleware
nav_order: 8
---

# Transactions

A transaction starts before a group of steps and commits after them, which is what a wrap does.

## Write the Wrap

This example works with any unit of work that has a similar shape:

```csharp
public interface IUnitOfWork
{
    Task<ITransaction> BeginAsync( CancellationToken cancellation );
}

public interface ITransaction : IAsyncDisposable
{
    Task CommitAsync( CancellationToken cancellation );
}

public static class TransactionMiddleware
{
    public static IPipelineBuilder<TStart, TOutput> WithTransaction<TStart, TOutput>(
        this IPipelineBuilder<TStart, TOutput> builder, IUnitOfWork unitOfWork )
    {
        return builder.WrapAsync( async ( context, argument, next ) =>
        {
            // Rolls back on dispose, unless it was committed.
            await using var transaction = await unitOfWork.BeginAsync( context.CancellationToken );

            var result = await next( context, argument );

            if ( context.Success )
                await transaction.CommitAsync( context.CancellationToken );

            return result;
        } );
    }
}
```

## Check Success Before You Commit

The check of `context.Success` is essential. Only an exception from a step throws through the wrap. A failed validation, a canceled
step, and an error in a composed command return normally, and would commit without the check:

```csharp
var pipeline = PipelineFactory
    .Start<int>()
    .Call( ( ctx, arg ) => Console.WriteLine( "insert" ) )
    .CancelIf( ( ctx, arg ) => arg == 0 )
    .Call( ( ctx, arg ) => Console.WriteLine( "update" ) )
    .WithTransaction( new ConsoleUnitOfWork() )
    .Build();

await pipeline( new PipelineContext(), 0 );

public class ConsoleUnitOfWork : IUnitOfWork
{
    public Task<ITransaction> BeginAsync( CancellationToken cancellation ) => Task.FromResult<ITransaction>( new Transaction() );

    private class Transaction : ITransaction
    {
        private bool _committed;

        public Task CommitAsync( CancellationToken cancellation )
        {
            _committed = true;
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync()
        {
            Console.WriteLine( _committed ? "commit" : "rollback" );
            return ValueTask.CompletedTask;
        }
    }
}
```

```text title="Output"
insert
rollback
```

If your pipelines return early on purpose and should then commit, test `!context.IsError` and the validation state instead.

## Keep the Scope Small

- **Do not call other services inside a transaction.** Fetch first in one command, and write in another. The transaction then
  does not stay open while a remote service answers.
- **Do not nest transactions by accident.** When a command with a transaction composes another one that has its own, the inner one
  commits first. If the outer one then fails, the inner work stays.
- **Send messages after the commit.** A message sent from a step is already gone when the transaction rolls back.

A command that only coordinates others should have no transaction of its own. See
[Compose commands of different kinds](../pipeline-profiles.html#composing-commands).

## Parallel Branches

Each branch of `WaitAll` has its own context. If a composed command fails in a branch, `context.Success` is still `true` for the
wrap, and the transaction commits. Pass the failure on in the reducer. See
[Handle errors in a branch](../syntax/parallel.html#handle-errors-in-a-branch).

## Share a Unit of Work

Inject the unit of work into the [profile](../pipeline-profiles.html) that adds the wrap, and into the command that uses it. When both
have a scoped lifetime, they get the same instance in one request.
