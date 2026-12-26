using ModularRouting.Contracts;

namespace Api.Customers;

/// <summary>Built-in customers module: registers through the shared contract like plugin
/// modules do (explicit registration list lives in the host, Program.cs).</summary>
public static class CustomersModule
{
    public static ModuleDescriptor Descriptor { get; } = new("customers", "1.0.0");

    public static void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/customers", (ICustomerRepository repository) =>
            Results.Json(repository.GetAll()));

        endpoints.MapGet("/api/customers/{id:int}", (ICustomerRepository repository, int id) =>
            repository.GetById(id) is Customer customer
                ? Results.Json(customer)
                : Results.NotFound());

        endpoints.MapPost("/api/customers", (ICustomerRepository repository, CreateCustomerRequest request) =>
        {
            if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Email))
            {
                return Results.BadRequest(new { error = "Name and email are required" });
            }

            var customer = repository.Add(request.Name.Trim(), request.Email.Trim());
            return Results.Created($"/api/customers/{customer.Id}", customer);
        });
    }
}

record CreateCustomerRequest(string Name, string Email);