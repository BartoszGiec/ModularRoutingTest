using System.Reflection;
using Api.Customers;
using Api.Modules;
using Api.Products;
using FluentMigrator.Runner;
using Microsoft.Data.SqlClient;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("ModularRoutingTest")
    ?? throw new InvalidOperationException(
        "Connection string 'ModularRoutingTest' is not configured. See README.md (user-secrets).");

builder.Services.AddSingleton<ICustomerRepository>(_ => new SqlCustomerRepository(connectionString));
builder.Services.AddSingleton<IProductRepository>(_ => new SqlProductRepository(connectionString));
builder.Services.AddSingleton<IModuleStatusRepository>(_ => new SqlModuleStatusRepository(connectionString));

builder.Services.AddFluentMigratorCore()
    .ConfigureRunner(runnerBuilder => runnerBuilder
        .AddSqlServer()
        .WithGlobalConnectionString(connectionString)
        .ScanIn(Assembly.GetExecutingAssembly()).For.Migrations());

var app = builder.Build();

EnsureDatabaseExists(connectionString);

using (var scope = app.Services.CreateScope())
{
    var migrationRunner = scope.ServiceProvider.GetRequiredService<IMigrationRunner>();
    migrationRunner.MigrateUp();
}

var moduleStatusRepository = app.Services.GetRequiredService<IModuleStatusRepository>();

app.Use(async (context, next) =>
{
    var moduleId = GetBlockedModuleId(context.Request.Path);
    if (moduleId != null && !moduleStatusRepository.IsEnabled(moduleId))
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        await context.Response.WriteAsJsonAsync(new { error = $"Module '{moduleId}' is disabled" });
        return;
    }

    await next();
});

app.MapGet("/api/health", () => Results.Json(new { status = "ok" }));

app.MapGet("/api/modules", (IModuleStatusRepository repository) =>
    Results.Json(repository.GetAll()));

app.MapPatch("/api/modules/{id}", (IModuleStatusRepository repository, string id, UpdateModuleRequest request) =>
{
    if (request.IsEnabled is null)
    {
        return Results.BadRequest(new { error = "isEnabled is required" });
    }

    if (!repository.SetEnabled(id, request.IsEnabled.Value))
    {
        return Results.NotFound();
    }

    return Results.Json(new ModuleStatus(id, request.IsEnabled.Value));
});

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

// FluentMigrator does not create a missing database; connect to master and create it.
static void EnsureDatabaseExists(string connectionString)
{
    var databaseName = new SqlConnectionStringBuilder(connectionString).InitialCatalog;
    var masterConnectionString = new SqlConnectionStringBuilder(connectionString)
    {
        InitialCatalog = "master",
    }.ConnectionString;

    using var connection = new SqlConnection(masterConnectionString);
    using var command = connection.CreateCommand();
    command.CommandText = $"IF DB_ID(N'{databaseName}') IS NULL CREATE DATABASE [{databaseName}];";
    connection.Open();
    command.ExecuteNonQuery();
}

// Maps /api/{module}/... to the module id for endpoints guarded by the Modules table.
static string? GetBlockedModuleId(PathString path)
{
    var segments = path.Value?.Split('/', StringSplitOptions.RemoveEmptyEntries);
    if (segments is { Length: >= 2 } && segments[0] == "api")
    {
        return segments[1] is "customers" or "products" ? segments[1] : null;
    }

    return null;
}

record CreateCustomerRequest(string Name, string Email);

record CreateProductRequest(string Name, decimal Price);

record UpdateModuleRequest(bool? IsEnabled);