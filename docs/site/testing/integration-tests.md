---
title: Integration Tests
description: "Test endpoints and commands together with WebApplicationFactory, and keep test applications apart."
parent: Testing
nav_order: 3
---

# Integration Tests

`WebApplicationFactory` tests the endpoints with everything registered as in production. Keep in mind that the
[context factory is one per process](../dependency-injection.html#one-factory-per-process). When a test run starts several applications, the
second one would use the services of the first. Reset the factory when each application starts:

```csharp
using Microsoft.AspNetCore.Mvc.Testing;

public class OrdersApplication<TProgram> : WebApplicationFactory<TProgram> where TProgram : class
{
    protected override void ConfigureWebHost( IWebHostBuilder builder )
    {
        builder.ConfigureServices( services =>
            services.AddSingleton( provider =>
                PipelineContextFactory.CreateFactory( provider, resetFactory: true )
            )
        );
    }
}
```

This registration replaces the one from `AddPipeline`. Do not run test classes that start different applications in parallel.
