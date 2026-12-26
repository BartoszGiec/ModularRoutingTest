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

// Plugin discovery runs before the host is built (task 04): manifests are validated and
// assemblies loaded here; skip messages are logged once the logger exists (fail-soft).
var pluginsPath = Path.GetFullPath(Path.Combine(
    builder.Environment.ContentRootPath,
    builder.Configuration["Modules:PluginsPath"] ?? "../../Plugins"));
var hostVersion = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.0.0";
var discoveryResult = PluginDiscovery.Scan(pluginsPath, hostVersion);
var staticRequestPath = builder.Configuration["Modules:StaticRequestPath"] ?? "/modules-static";

// Explicit registration list of built-in modules; discovered plugins join the same catalog.
IModule[] builtInModules = [new CustomersModule(), new ProductsModule()];

// Decision 13 (task 07): the startup upsert and the collision filter both work on the ids
// the host actually registers — built-ins first, then discovered plugins whose id does not
// collide with an already-registered one. The catalog is still empty at this point (it fills
// while endpoints are mapped), so collisions are computed against the built-in id set.
var builtInIds = builtInModules
    .Select(module => module.Descriptor.Id)
    .ToHashSet(StringComparer.Ordinal);
var registerableModules = ModuleRegistration.FilterCollisions(builtInIds, discoveryResult.Modules);

builder.Services.AddFluentMigratorCore()
    .ConfigureRunner(runnerBuilder =>
    {
        runnerBuilder
            .AddSqlServer()
            .WithGlobalConnectionString(connectionString)
            .ScanIn(Assembly.GetExecutingAssembly()).For.Migrations();

        // Decision 9: the host's runner also executes migrations from the assemblies of
        // discovered modules — module migrations run at startup ("install at restart",
        // decision 15). A migration failure is fatal by design (task 07, fail-fast): one
        // FluentMigrator runner cannot isolate per-module state, and a half-applied
        // migration is worse than a host that refuses to start.
        foreach (var module in registerableModules)
        {
            runnerBuilder.ScanIn(module.GetType().Assembly).For.Migrations();
        }
    });

var app = builder.Build();

foreach (var message in discoveryResult.Skipped)
{
    app.Logger.LogWarning("Plugin discovery: {Message}", message);
}

// A discovered plugin whose id collides with a built-in is not registered (task 07:
// registerableModules excludes it); log every excluded module so the skip stays visible.
foreach (var module in discoveryResult.Modules)
{
    if (!registerableModules.Contains(module))
    {
        app.Logger.LogWarning(
            "Plugin discovery: module id '{Id}' collides with an already registered module — module skipped.",
            module.Descriptor.Id);
    }
}

EnsureDatabaseExists(connectionString);

using (var scope = app.Services.CreateScope())
{
    var migrationRunner = scope.ServiceProvider.GetRequiredService<IMigrationRunner>();
    migrationRunner.MigrateUp();
}

var moduleStatusRepository = app.Services.GetRequiredService<IModuleStatusRepository>();

// Decision 13 (task 07): startup upsert — every module the host registers (built-ins plus
// collision-free discovered plugins) gets a Modules row. Missing rows are inserted disabled
// (fail-closed, decision 14); existing rows are never touched, so an administrator's
// enable/disable choice survives restarts.
moduleStatusRepository.InsertMissing(
    builtInIds.Concat(registerableModules.Select(module => module.Descriptor.Id)).ToArray());

// Decision 18: GET /api/modules also advertises frontend entry points discovered under
// Plugins/<Id>/web. Merge = DB rows first; a discovered id without a row is appended
// disabled (fail-closed, decision 14). Since the task-07 upsert creates the row for every
// registered module, the append is defense in depth (e.g. a row deleted manually between
// startups).
var discoveredIds = registerableModules.Select(module => module.Descriptor.Id).ToArray();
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

// Collision-skipped modules are excluded from registerableModules and were logged above.
foreach (var module in registerableModules)
{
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
