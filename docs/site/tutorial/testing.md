---
title: "7. Test the Commands"
description: "Part 7 of the tutorial: test commands with their validators, claims checks, and middleware, without a web server."
parent: "Tutorial: Order Service"
nav_order: 7
---

# 7. Test the Commands

A command has no dependency on HTTP, so a test can create it and run it. In this part you test the result of a valid order, an
invalid order, and a denied caller.

## Create the Test Project

Run these commands in the folder that contains `OrderService`:

```bash
dotnet new mstest -n OrderService.Tests
cd OrderService.Tests
dotnet add reference ../OrderService/OrderService.csproj
dotnet add package Hyperbee.Pipeline.TestHelpers
rm Test1.cs
```

## Create the Command

The test helper `PipelineContextFactoryFixture` builds a context factory with the validators and services that the test
needs. The user is one of those services:

```csharp title="../OrderService.Tests/PlaceOrderCommandTests.cs"
using System.Security.Claims;
using Hyperbee.Pipeline.Auth;
using Hyperbee.Pipeline.TestHelpers;
using Hyperbee.Pipeline.Validation;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using OrderService.Orders;
using OrderService.Pipelines;
using OrderService.Security;

namespace OrderService.Tests;

[TestClass]
public class PlaceOrderCommandTests
{
    private readonly InMemoryOrderStore _store = new();

    [TestMethod]
    public async Task Should_apply_discount_and_save()
    {
        var command = CreateCommand( Permissions.WriteOrders );
        var request = new PlaceOrder( "c-1", [new OrderLine( "A1", 2, 100m )] );

        var (context, order) = await command.ExecuteAsync( request );

        context.ThrowIfError();
        context.ThrowIfInvalid();

        Assert.AreEqual( 180m, order.Total );
        Assert.AreEqual( order, await _store.FindAsync( order.Id, CancellationToken.None ) );
    }

    [TestMethod]
    public async Task Should_reject_order_without_lines()
    {
        var command = CreateCommand( Permissions.WriteOrders );

        var (context, _) = await command.ExecuteAsync( new PlaceOrder( "c-1", [] ) );

        Assert.IsFalse( context.IsValid() );
        Assert.AreEqual( nameof( PlaceOrder.Lines ), context.ValidationFailures().Single().PropertyName );
    }

    [TestMethod]
    public async Task Should_deny_caller_without_permission()
    {
        var command = CreateCommand( Permissions.ReadOrders );
        var request = new PlaceOrder( "c-1", [new OrderLine( "A1", 2, 100m )] );

        var (context, order) = await command.ExecuteAsync( request );

        Assert.IsNull( order );
        Assert.IsTrue( context.IsCanceled );
        Assert.AreEqual( 403, ((IStatusCodeHttpResult) context.CancellationValue).StatusCode );
    }

    private PlaceOrderCommand CreateCommand( string permission )
    {
        var identity = new ClaimsIdentity( [new Claim( Permissions.ClaimType, permission )], authenticationType: "Test" );

        var contextFactory = new PipelineContextFactoryFixture()
            .WithValidator<PlaceOrder, PlaceOrderValidator>()
            .WithServices( services => services
                .AddClaimPrincipalAccessor( new TestClaimsAccessor( new ClaimsPrincipal( identity ) ) )
            )
            .Create();

        return new PlaceOrderCommand(
            _store,
            new WriteOrdersPipelineFactory( new WriteOrdersProfile(), new DefaultProfile() ),
            contextFactory,
            NullLogger<PlaceOrderCommand>.Instance );
    }

    private sealed class TestClaimsAccessor( ClaimsPrincipal user ) : IClaimsPrincipalAccessor
    {
        public ClaimsPrincipal ClaimsPrincipal => user;
    }
}
```

The test uses the real factory and profiles. It would fail if someone removed the claims check from the profile, or the
validator from the pipeline.

## Run the Tests

```bash
dotnet test
```

All three tests pass.

## What You Built

- **Commands** hold the steps of one operation, and nothing else.
- **Profiles** hold what every operation of a kind has in common: logging, telemetry, and claims checks.
- **`ToResult`** maps every outcome to HTTP in one place.
- **Tests** run the same pipeline that production runs.

## Where to Go Next

- [Middleware](../middleware.html): retries, transactions, and exception mapping.
- [Composing Commands](../commands/composing.html): use one command as a step in another.
- [Caching](../caching.html): cache a step, without caching past a claims check.
- [API Reference](../reference.html): every method, by package.
