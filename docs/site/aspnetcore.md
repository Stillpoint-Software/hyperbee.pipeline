---
title: ASP.NET Core
description: "Turn command results into HTTP responses with ToResult, including problem details for validation, claims, and errors."
nav_order: 12
---

# ASP.NET Core

`Hyperbee.Pipeline.AspNetCore` turns the result of a command into an `IResult`, with the right status code for each outcome.

```bash
dotnet add package Hyperbee.Pipeline.AspNetCore
```

## An Endpoint

```csharp
using Hyperbee.Pipeline.AspNetCore.Extensions;

app.MapPost( "/orders", async (
    PlaceOrder request,
    ICommandFunction<PlaceOrder, Order> placeOrder,
    CancellationToken cancellation ) =>
{
    var result = await placeOrder.ExecuteAsync( request, cancellation );
    return result.ToResult();
} );
```

The endpoint has no error handling, because `ToResult` covers every outcome:

| Outcome | Response |
| ------- | -------- |
| Success, with a value | `200 OK`, with the value as JSON |
| Success, with `null` | `404 Not Found` |
| Validation failure | `422`, or the status of the [failure type](validation/failures.html#failure-types), with problem details |
| Denied by a [claims check](security.html) | `401` or `403` |
| Canceled with an `IResult` as the value | That result |
| Exception | `500`, with problem details that do not reveal the exception |

Problem details follow [RFC 9457](https://www.rfc-editor.org/rfc/rfc9457), which replaced RFC 7807.

## Pass the Cancellation Token

Take a `CancellationToken` in the endpoint and pass it to `ExecuteAsync`. When the client goes away, the pipeline stops.

## Controllers

A controller action can return an `IResult` too:

```csharp
using Hyperbee.Pipeline.AspNetCore.Extensions;
using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route( "orders" )]
public class OrdersController( ICommandFunction<Guid, Order> getOrder ) : ControllerBase
{
    [HttpGet( "{id:guid}" )]
    public async Task<IResult> Get( Guid id, CancellationToken cancellation )
    {
        var result = await getOrder.ExecuteAsync( id, cancellation );
        return result.ToResult();
    }
}
```

## In This Section

- [Results](aspnetcore/results.html): shape the response, and return files, headers, and `204 No Content`.
- [Result Mapper](aspnetcore/result-mapper.html): change how outcomes map to responses, for one endpoint or for all.
