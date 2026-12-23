using Api.Customers;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<ICustomerRepository, InMemoryCustomerRepository>();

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

app.Run();

record CreateCustomerRequest(string Name, string Email);