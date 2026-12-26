using ModularRouting.Contracts;

namespace Api.Products;

/// <summary>Built-in products module: registers through the shared contract like plugin
/// modules do (explicit registration list lives in the host, Program.cs).</summary>
public static class ProductsModule
{
    public static ModuleDescriptor Descriptor { get; } = new("products", "1.0.0");

    public static void MapEndpoints(IEndpointRouteBuilder endpoints)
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