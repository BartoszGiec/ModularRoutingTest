using System.Reflection;
using Api.Customers;
using Api.Modules;
using Api.Products;
using FluentMigrator.Runner;
using Microsoft.Data.SqlClient;
using ModularRouting.Contracts;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("ModularRoutingTest")
    ?? throw new InvalidOperationException(
        "Connection string 'ModularRoutingTest' is not configured. See README.md (user-secrets).");

builder.Services.AddSingleton<ICustomerRepository>(_ => new SqlCustomerRepository(connectionString));
builder.Services.AddSingleton<IProductRepository>(_ => new SqlProductRepository(connectionString));
builder.Services.AddSingleton<IModuleStatusRepository>(_ => new SqlModuleStatusRepository(connectionString));

var moduleCatalog = new ModuleCatalog();
builder.Services.AddSingleton(moduleCatalog);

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
    var moduleId = moduleCatalog.GetModuleIdForPath(context.Request.Path);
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

// Explicit registration list of built-in modules (plugins join the same catalog in task 04).
app.MapModuleEndpoints(moduleCatalog, CustomersModule.Descriptor, CustomersModule.MapEndpoints);
app.MapModuleEndpoints(moduleCatalog, ProductsModule.Descriptor, ProductsModule.MapEndpoints);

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

record UpdateModuleRequest(bool? IsEnabled);
