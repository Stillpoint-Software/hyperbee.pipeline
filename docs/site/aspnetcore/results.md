---
title: Results
description: "Shape the HTTP response of a command: project the body, return 201 Created, files, headers, or 204 No Content."
parent: ASP.NET Core
nav_order: 1
---

# Results

## Shape the Body

Pass a function to choose what the client sees. It runs only on success:

```csharp
using Hyperbee.Pipeline.AspNetCore.Extensions;

app.MapGet( "/orders/{id:guid}", async ( Guid id, ICommandFunction<Guid, Order> getOrder, CancellationToken cancellation ) =>
{
    var result = await getOrder.ExecuteAsync( id, cancellation );
    return result.ToResult( order => new { order.Id, order.Total } );
} );
```

If the command can succeed with `null`, handle it in the function: `order => order is null ? null : new { … }`. A `null` body gives a 404.

## Return Another Success Status

When the function returns an `IResult`, that is the response:

```csharp
using Hyperbee.Pipeline.AspNetCore.Extensions;

app.MapPost( "/orders", async ( PlaceOrder request, ICommandFunction<PlaceOrder, Order> placeOrder, CancellationToken cancellation ) =>
{
    var result = await placeOrder.ExecuteAsync( request, cancellation );
    return result.ToResult( order => Results.Created( $"/orders/{order.Id}", order ) );
} );
```

## No Content

A command procedure returns no value, and `ToResult` answers `200 OK` with an empty body. `WithNoContent` turns a success into a 204, and
leaves failures alone:

```csharp
using Hyperbee.Pipeline.AspNetCore.Extensions;

app.MapDelete( "/orders/{id:guid}", async ( Guid id, ICommandProcedure<Guid> deleteOrder, CancellationToken cancellation ) =>
{
    var result = await deleteOrder.ExecuteAsync( id, cancellation );
    return result.ToResult().WithNoContent();
} );
```

## Headers

`WithHeader` adds a response header. It does nothing when the value is `null` or empty, so it is safe to use before you know the outcome:

```csharp
using Hyperbee.Pipeline.AspNetCore.Extensions;

public record Document( string Name, string Version );

public static class DocumentEndpoints
{
    public static void MapDocuments( this IEndpointRouteBuilder app )
    {
        app.MapGet( "/documents/{name}", async ( string name, ICommandFunction<string, Document> getDocument ) =>
        {
            var result = await getDocument.ExecuteAsync( name );

            return result
                .ToResult()
                .WithHeader( "ETag", result.Result?.Version );
        } );
    }
}
```

`WithHeader` can be repeated, and combined with `WithNoContent`. The headers are also sent with a failure.

## Files

`ToFileResult` sends the `Stream` that a command returns. Failures are mapped as usual:

```csharp
using Hyperbee.Pipeline.AspNetCore.Extensions;

app.MapGet( "/invoices/{id:guid}", async ( Guid id, ICommandFunction<Guid, Stream> getInvoice, CancellationToken cancellation ) =>
{
    var result = await getInvoice.ExecuteAsync( id, cancellation );
    return result.ToFileResult( "application/pdf" );
} );
```

The content type defaults to `application/json`.

## Validation Responses

Validation failures become problem details, with an entry for each failure:

```json
{
  "type": "https://tools.ietf.org/html/rfc4918#section-11.2",
  "title": "Unprocessable Entity",
  "status": 422,
  "detail": "One or more validation errors occurred.",
  "errors": [
    {
      "propertyName": "CustomerId",
      "errorMessage": "'Customer Id' must not be empty.",
      "errorCode": "NotEmptyValidator",
      "attemptedValue": ""
    }
  ]
}
```

When failures have different types, the response has one status. The first of these that applies wins: 404, 403, 401, and then the lowest
of the others.

`attemptedValue` repeats what the client sent. See
[Keep sensitive data out of responses](../security/hardening.html#keep-sensitive-data-out-of-responses) before you validate secrets.

## Early Returns

A pipeline that stops with `Cancel` or `CancelWith` is not a failure. `ToResult` returns its value as a success. To choose the response in
the pipeline itself, cancel with an `IResult`:

```csharp
var pipeline = PipelineFactory
    .Start<Guid>()
    .Call( ( ctx, id ) => ctx.CancelAfter( Results.StatusCode( StatusCodes.Status410Gone ) ) )
    .Build();
```

This ties the command to HTTP. Prefer a [failure type](../validation/failures.html#failure-types) when the command is also used elsewhere.
