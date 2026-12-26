using ModularRouting.Contracts;

namespace Api.Products;

/// <summary>Built-in products module: implements the same IModule contract as plugin
/// modules (the explicit registration list lives in the host, Program.cs).</summary>
public sealed class ProductsModule : IModule
{
    public ModuleDescriptor Descriptor { get; } = new("products", "1.0.0");

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/products", (IProductRepository repository) =>
            Results.Json(repository.GetAll()));

        endpoints.MapGet("/api/products/{id:int}", (IProductRepository repository, int id) =>
            repository.GetById(id) is Product product
                ? Results.Json(product)
                : Results.NotFound());

        endpoints.MapPost("/api/products", (IProductRepository repository, CreateProductRequest request) =>
        {
            if (string.IsNullOrWhiteSpace(request.Name) || request.Price <= 0)
            {
                return Results.BadRequest(new { error = "Name is required and price must be positive" });
            }

            var product = repository.Add(request.Name.Trim(), request.Price);
            return Results.Created($"/api/products/{product.Id}", product);
        });
    }
}

record CreateProductRequest(string Name, decimal Price);
