using Api.Modules.Discovery;
using Microsoft.AspNetCore.Routing;
using ModularRouting.Contracts;

namespace Api.Tests;

/// <summary>Stands in for a plugin assembly's entry point: the test assembly is copied into
/// fake plugin directories, so discovery loads it and finds exactly this module.</summary>
public sealed class FakePluginModule : IModule
{
    public ModuleDescriptor Descriptor { get; } = new("fake", "1.0.0");

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        // No-op: discovery tests never map endpoints.
    }
}

public class PluginDiscoveryTests : IDisposable
{
    private const string ValidManifest = """
        { "id": "fake", "version": "1.0.0", "hostVersionRange": "1.x", "entryAssembly": "plugin.dll" }
        """;

    private readonly string root = Path.Combine(Path.GetTempPath(), $"mrt-discovery-{Guid.NewGuid():N}");

    public PluginDiscoveryTests() => Directory.CreateDirectory(root);

    public void Dispose()
    {
        if (Directory.Exists(root))
        {
            Directory.Delete(root, true);
        }
    }

    private string CreatePluginDirectory(string name, string? manifestJson, bool copyTestAssembly = false)
    {
        var directory = Path.Combine(root, name);
        Directory.CreateDirectory(directory);

        if (manifestJson is not null)
        {
            File.WriteAllText(Path.Combine(directory, "manifest.json"), manifestJson);
        }

        if (copyTestAssembly)
        {
            // The copy has the same assembly identity as the already-loaded test assembly,
            // so Assembly.LoadFrom resolves deterministically and GetTypes finds
            // FakePluginModule (id "fake") — the single IModule in this assembly.
            File.Copy(typeof(PluginDiscoveryTests).Assembly.Location, Path.Combine(directory, "plugin.dll"));
        }

        return directory;
    }

    [Fact]
    public void Scan_MissingDirectory_ReturnsEmptyWithMessage()
    {
        var result = PluginDiscovery.Scan(Path.Combine(root, "nonexistent"), "1.0.0");

        Assert.Empty(result.Modules);
        var skip = Assert.Single(result.Skipped);
        Assert.Contains("not found", skip);
    }

    [Fact]
    public void Scan_EmptyDirectory_ReturnsEmptyResult()
    {
        var result = PluginDiscovery.Scan(root, "1.0.0");

        Assert.Empty(result.Modules);
        Assert.Empty(result.Skipped);
    }

    [Fact]
    public void Scan_DirectoryWithoutManifest_Skips()
    {
        CreatePluginDirectory("aaa-nomanifest", manifestJson: null);

        var result = PluginDiscovery.Scan(root, "1.0.0");

        Assert.Empty(result.Modules);
        var skip = Assert.Single(result.Skipped);
        Assert.Contains("missing manifest.json", skip);
    }

    [Fact]
    public void Scan_InvalidJson_Skips()
    {
        CreatePluginDirectory("aaa-bad", "{ not json");

        var result = PluginDiscovery.Scan(root, "1.0.0");

        Assert.Empty(result.Modules);
        var skip = Assert.Single(result.Skipped);
        Assert.Contains("invalid manifest.json", skip);
    }

    [Fact]
    public void Scan_MissingFields_Skips()
    {
        CreatePluginDirectory("aaa-incomplete", """
            { "id": "fake", "version": "1.0.0" }
            """);

        var result = PluginDiscovery.Scan(root, "1.0.0");

        Assert.Empty(result.Modules);
        var skip = Assert.Single(result.Skipped);
        Assert.Contains("manifest requires", skip);
    }

    [Theory]
    [InlineData("bad id")]
    [InlineData("a/b")]
    public void Scan_InvalidId_Skips(string id)
    {
        CreatePluginDirectory("aaa-badid", $$"""
            { "id": "{{id}}", "version": "1.0.0", "hostVersionRange": "1.x", "entryAssembly": "plugin.dll" }
            """);

        var result = PluginDiscovery.Scan(root, "1.0.0");

        Assert.Empty(result.Modules);
        var skip = Assert.Single(result.Skipped);
        Assert.Contains("not a valid single path segment", skip);
    }

    [Fact]
    public void Scan_HostVersionMismatch_Skips()
    {
        CreatePluginDirectory("aaa-wrongver", """
            { "id": "fake", "version": "1.0.0", "hostVersionRange": "2.x", "entryAssembly": "plugin.dll" }
            """);

        var result = PluginDiscovery.Scan(root, "1.0.0");

        Assert.Empty(result.Modules);
        var skip = Assert.Single(result.Skipped);
        Assert.Contains("does not match required range", skip);
    }

    [Fact]
    public void Scan_MissingEntryAssembly_Skips()
    {
        CreatePluginDirectory("aaa-nodll", ValidManifest);

        var result = PluginDiscovery.Scan(root, "1.0.0");

        Assert.Empty(result.Modules);
        var skip = Assert.Single(result.Skipped);
        Assert.Contains("entry assembly 'plugin.dll' not found", skip);
    }

    [Fact]
    public void Scan_ValidPlugin_LoadsModule()
    {
        CreatePluginDirectory("aaa-good", ValidManifest, copyTestAssembly: true);

        var result = PluginDiscovery.Scan(root, "1.0.0");

        var module = Assert.Single(result.Modules);
        Assert.Equal("fake", module.Descriptor.Id);
        Assert.Equal("1.0.0", module.Descriptor.Version);
        Assert.Empty(result.Skipped);
    }

    [Fact]
    public void Scan_DuplicateIdAcrossDirectories_FirstWinsSecondSkipped()
    {
        CreatePluginDirectory("aaa-first", ValidManifest, copyTestAssembly: true);
        CreatePluginDirectory("zzz-second", ValidManifest, copyTestAssembly: true);

        var result = PluginDiscovery.Scan(root, "1.0.0");

        Assert.Equal("fake", Assert.Single(result.Modules).Descriptor.Id);
        var skip = Assert.Single(result.Skipped);
        Assert.Contains("already claimed", skip);
    }

    [Fact]
    public void Scan_ModuleIdMismatchingManifest_Skips()
    {
        CreatePluginDirectory("aaa-mismatch", """
            { "id": "other", "version": "1.0.0", "hostVersionRange": "1.x", "entryAssembly": "plugin.dll" }
            """, copyTestAssembly: true);

        var result = PluginDiscovery.Scan(root, "1.0.0");

        Assert.Empty(result.Modules);
        var skip = Assert.Single(result.Skipped);
        Assert.Contains("does not match manifest id", skip);
    }

    [Fact]
    public void LoadModules_FindsSingleFakeModuleInTestAssembly()
    {
        var found = PluginDiscovery.LoadModules(typeof(PluginDiscoveryTests).Assembly);

        var module = Assert.Single(found);
        Assert.Equal("fake", module.Descriptor.Id);
    }
}
