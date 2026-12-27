// Class library (not Web SDK): ASP.NET Core namespaces are not part of the implicit usings.
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ModularRouting.Contracts;

namespace Sales;

/// <summary>Sales plugin module: an independent class library (modules/Sales) built to
/// Plugins/Sales and discovered by the host through its manifest. The host has no
/// ProjectReference to this project (decision 10).</summary>
public sealed class SalesModule : IModule
{
    public ModuleDescriptor Descriptor { get; } = new("sales", "1.0.0");

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        // Discovery instantiates the module (Activator.CreateInstance); host DI knows nothing
        // about plugin types. Database access therefore goes through the host's configuration,
        // resolved lazily per request from the endpoint route builder's service provider.
        // The module never runs its own migration runner and never holds the connection
        // string (decision 9, read as: the module does not own or store it — it reads the
        // well-known key from the host's configuration at request time; variant D1, task 05).
        var store = new SalesItemStore(() => endpoints.ServiceProvider
            .GetRequiredService<IConfiguration>()
            .GetConnectionString("ModularRoutingTest")
            ?? throw new InvalidOperationException(
                "Connection string 'ModularRoutingTest' is not configured."));

        endpoints.MapGet("/api/sales/items", () => Results.Json(store.GetAll()));

        // Detail-page endpoint, shaped like the built-in modules' (CustomersModule:
        // Results.Json or Results.NotFound) — the Sales frontend reads it at /sales/:itemId.
        endpoints.MapGet("/api/sales/items/{id:int}", (int id) =>
            store.Get(id) is SalesItem item
                ? Results.Json(item)
                : Results.NotFound());

        endpoints.MapPost("/api/sales/items", (CreateSalesItemRequest request) =>
        {
            // Same price semantics as the built-in ProductsModule (price must be positive).
            if (string.IsNullOrWhiteSpace(request.Name) || request.Price <= 0)
            {
                return Results.BadRequest(new { error = "Name is required and price must be positive" });
            }

            var item = store.Add(request.Name.Trim(), request.Price);
            return Results.Created($"/api/sales/items/{item.Id}", item);
        });
    }
}

record CreateSalesItemRequest(string Name, decimal Price);
