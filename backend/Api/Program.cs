using Api.Customers;
using Api.Products;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<ICustomerRepository, InMemoryCustomerRepository>();
builder.Services.AddSingleton<IProductRepository, InMemoryProductRepository>();

var app = builder.Build();

app.MapGet("/api/health", () => Results.Json(new { status = "ok" }));

app.MapGet("/api/customers", (ICustomerRepository repository) =>
    Results.Json(repository.GetAll()));

app.MapGet("/api/customers/{id:int}", (ICustomerRepository repository, int id) =>
    repository.GetById(id) is Customer customer
        ? Results.Json(customer)
        : Results.NotFound());

app.MapPost("/api/customers", (ICustomerRepository repository, CreateCustomerRequest request) =>
{
    if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Email))
    {
        return Results.BadRequest(new { error = "Name and email are required" });
    }

    var customer = repository.Add(request.Name.Trim(), request.Email.Trim());
    return Results.Created($"/api/customers/{customer.Id}", customer);
});

app.MapGet("/api/products", (IProductRepository repository) =>
    Results.Json(repository.GetAll()));

app.MapGet("/api/products/{id:int}", (IProductRepository repository, int id) =>
    repository.GetById(id) is Product product
        ? Results.Json(product)
        : Results.NotFound());

app.MapPost("/api/products", (IProductRepository repository, CreateProductRequest request) =>
{
    if (string.IsNullOrWhiteSpace(request.Name) || request.Price <= 0)
    {
        return Results.BadRequest(new { error = "Name is required and price must be positive" });
    }

    var product = repository.Add(request.Name.Trim(), request.Price);
    return Results.Created($"/api/products/{product.Id}", product);
});

app.Run();

record CreateCustomerRequest(string Name, string Email);

record CreateProductRequest(string Name, decimal Price);