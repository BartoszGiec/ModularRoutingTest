using System.Reflection;
using System.Text;
using System.Text.Json;
using Api.Modules.Discovery;
using FluentMigrator;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using ModularRouting.Contracts;
using Sales;

namespace Api.Tests;

/// <summary>Unit tests for the Sales plugin module (modules/Sales). The plugin is referenced
/// by this test project only — the host (Api) has no reference to it (decision 10).</summary>
public class SalesModuleTests : IAsyncLifetime
{
    private WebApplication _app = null!;
    private string _baseUrl = null!;

    private sealed record ManifestDto(string? Id, string? Version, string? HostVersionRange, string? EntryAssembly);

    private static readonly JsonSerializerOptions ManifestJsonOptions = new() { PropertyNameCaseInsensitive = true };

    public async Task InitializeAsync()
    {
        // A real minimal host on an ephemeral port. The handler's validation path runs before
        // any database access (the connection string factory is lazy), so the 400 responses
        // are testable without a database.
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        _app = builder.Build();
        new SalesModule().MapEndpoints(_app);
        await _app.StartAsync();

        var addresses = _app.Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>();
        _baseUrl = addresses!.Addresses.Single();
    }

    public async Task DisposeAsync()
    {
        await _app.StopAsync();
        // WebApplication implements IAsyncDisposable explicitly.
        if (_app is IAsyncDisposable asyncDisposable)
        {
            await asyncDisposable.DisposeAsync();
        }
    }

    [Fact]
    public void Descriptor_IsValidSalesModule()
    {
        var descriptor = new SalesModule().Descriptor;

        Assert.Equal("sales", descriptor.Id);
        Assert.Equal("1.0.0", descriptor.Version);
        Assert.True(ModuleDescriptor.IsValidId(descriptor.Id));
    }

    [Fact]
    public void SalesAssembly_LoadsThroughDiscoverySeam()
    {
        // The same seam the host discovery uses: exactly one IModule, instantiable through
        // Activator.CreateInstance (parameterless constructor), with the manifest's id.
        var modules = PluginDiscovery.LoadModules(typeof(SalesModule).Assembly);

        var module = Assert.Single(modules);
        Assert.IsType<SalesModule>(module);
        Assert.Equal("sales", module.Descriptor.Id);
    }

    [Fact]
    public void Manifest_MatchesDescriptorAndHostVersionRange()
    {
        // Content files flow transitively through the ProjectReference, so the manifest
        // sits next to Sales.dll in the test output directory.
        var assemblyDirectory = Path.GetDirectoryName(typeof(SalesModule).Assembly.Location)!;
        var manifestPath = Path.Combine(assemblyDirectory, "manifest.json");
        Assert.True(File.Exists(manifestPath), $"manifest.json not found next to Sales.dll: {manifestPath}");

        var manifest = JsonSerializer.Deserialize<ManifestDto>(File.ReadAllText(manifestPath), ManifestJsonOptions);
        Assert.NotNull(manifest);

        var descriptor = new SalesModule().Descriptor;
        Assert.Equal(descriptor.Id, manifest!.Id);
        Assert.Equal(descriptor.Version, manifest.Version);
        Assert.Equal("Sales.dll", manifest.EntryAssembly);

        // Host version resolved the same way as in Program.cs (Api assembly version, default
        // 1.0.0): the range must genuinely accept it, not merely equal a literal.
        var hostVersion = typeof(Api.Modules.ModuleStatus).Assembly
            .GetName().Version?.ToString(3) ?? "0.0.0";
        Assert.True(
            HostVersionMatcher.IsCompatible(hostVersion, manifest.HostVersionRange),
            $"host version {hostVersion} does not match required range '{manifest.HostVersionRange}'");
    }

    [Fact]
    public void Migration_HasIdUniqueAcrossHostAndModule()
    {
        var salesMigrations = typeof(SalesModule).Assembly
            .GetTypes()
            .Select(type => type.GetCustomAttribute<MigrationAttribute>())
            .Where(attribute => attribute != null)
            .Select(attribute => attribute!.Version)
            .ToList();

        var migrationVersion = Assert.Single(salesMigrations);
        Assert.Equal(202612260001L, migrationVersion);

        // FluentMigrator keeps applied migrations in one shared Version table per database,
        // so module migration ids must never collide with host migration ids.
        var hostMigrationVersions = typeof(Api.Migrations.CreateModules).Assembly
            .GetTypes()
            .Select(type => type.GetCustomAttribute<MigrationAttribute>())
            .Where(attribute => attribute != null)
            .Select(attribute => attribute!.Version);

        Assert.DoesNotContain(migrationVersion, hostMigrationVersions);
    }

    [Theory]
    [InlineData("{\"name\":\"\",\"price\":5}")]
    [InlineData("{\"name\":\"X\",\"price\":0}")] // positive-price semantics, same as Products
    [InlineData("{\"name\":\"X\",\"price\":-1}")]
    [InlineData("{}")] // missing fields
    public async Task Post_InvalidPayload_Returns400(string json)
    {
        Assert.Equal(400, await PostSalesItemAsync(json));
    }

    private async Task<int> PostSalesItemAsync(string json)
    {
        using var client = new HttpClient();
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        using var response = await client.PostAsync($"{_baseUrl}/api/sales/items", content);
        return (int)response.StatusCode;
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("1.5")]
    public async Task Get_NonNumericId_Returns404(string id)
    {
        // The {id:int} route constraint rejects non-integer ids during route matching, before
        // the handler runs — so this is testable without a database (same lazy-connection
        // seam as the 400 tests above).
        using var client = new HttpClient();
        using var response = await client.GetAsync($"{_baseUrl}/api/sales/items/{id}");
        Assert.Equal(404, (int)response.StatusCode);
    }
}
