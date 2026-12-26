using System.Reflection;
using Api.Customers;
using Api.Modules;
using Api.Modules.Discovery;
using Api.Products;
using FluentMigrator.Runner;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.FileProviders;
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

// Plugin discovery runs before the host is built (task 04): manifests are validated and
// assemblies loaded here; skip messages are logged once the logger exists (fail-soft).
var pluginsPath = Path.GetFullPath(Path.Combine(
    builder.Environment.ContentRootPath,
    builder.Configuration["Modules:PluginsPath"] ?? "../../Plugins"));
var hostVersion = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.0.0";
var discoveryResult = PluginDiscovery.Scan(pluginsPath, hostVersion);
var staticRequestPath = builder.Configuration["Modules:StaticRequestPath"] ?? "/modules-static";

var app = builder.Build();

foreach (var message in discoveryResult.Skipped)
{
    app.Logger.LogWarning("Plugin discovery: {Message}", message);
}

EnsureDatabaseExists(connectionString);

using (var scope = app.Services.CreateScope())
{
    var migrationRunner = scope.ServiceProvider.GetRequiredService<IMigrationRunner>();
    migrationRunner.MigrateUp();
}

var moduleStatusRepository = app.Services.GetRequiredService<IModuleStatusRepository>();

// Explicit registration list of built-in modules; discovered plugins join the same catalog.
IModule[] builtInModules = [new CustomersModule(), new ProductsModule()];

// Decision 18: GET /api/modules also advertises frontend entry points discovered under
// Plugins/<Id>/web. Merge = DB rows first, then discovered ids without a row appended as
// disabled (fail-closed, decision 14) until task 07 upserts detected modules at startup.
var builtInIds = builtInModules
    .Select(module => module.Descriptor.Id)
    .ToHashSet(StringComparer.Ordinal);
var discoveredIds = discoveryResult.Modules.Select(module => module.Descriptor.Id).ToArray();
var webEntryPoints = new Dictionary<string, string>(StringComparer.Ordinal);
foreach (var assets in discoveryResult.WebAssets)
{
    // A plugin colliding with a built-in id is not registered below; it keeps no web assets.
    if (builtInIds.Contains(assets.ModuleId))
    {
        continue;
    }

    webEntryPoints[assets.ModuleId] = $"{staticRequestPath}/{assets.ModuleId}/{assets.EntryPath}";
}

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

// Serve Plugins/<Id>/web under the static request path (decision 18). PhysicalFileProvider
// sandboxes each web root, so nothing outside web/ can be requested. Static assets are
// served regardless of the module status — assets are not sensitive; API routes and
// frontend route registration stay fail-closed.
foreach (var assets in discoveryResult.WebAssets)
{
    if (!webEntryPoints.ContainsKey(assets.ModuleId))
    {
        continue;
    }

    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(assets.WebDirectory),
        RequestPath = $"{staticRequestPath}/{assets.ModuleId}",
    });
}

app.MapGet("/api/health", () => Results.Json(new { status = "ok" }));

app.MapGet("/api/modules", (IModuleStatusRepository repository) =>
    Results.Json(ModuleSummaries.Merge(repository.GetAll(), discoveredIds, webEntryPoints)));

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

foreach (var module in builtInModules)
{
    app.MapModuleEndpoints(moduleCatalog, module.Descriptor, module.MapEndpoints);
}

foreach (var module in discoveryResult.Modules)
{
    if (moduleCatalog.Descriptors.Any(descriptor => descriptor.Id == module.Descriptor.Id))
    {
        app.Logger.LogWarning(
            "Plugin discovery: module id '{Id}' collides with an already registered module — module skipped.",
            module.Descriptor.Id);
        continue;
    }

    app.MapModuleEndpoints(moduleCatalog, module.Descriptor, module.MapEndpoints);
}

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
