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

    // Manifest with a web entry point; the directory name follows the Plugins/<Id>/
    // convention (case-insensitive match with the manifest id, task 06).
    private static string ManifestWithWeb(string webEntryPoint) => $$"""
        { "id": "fake", "version": "1.0.0", "hostVersionRange": "1.x", "entryAssembly": "plugin.dll", "webEntryPoint": "{{webEntryPoint}}" }
        """;

    private void CreateWebFile(string pluginDirectory, string relativePathUnderWeb)
    {
        var fullPath = Path.Combine(pluginDirectory, "web", relativePathUnderWeb);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        File.WriteAllText(fullPath, "// spike placeholder");
    }

    [Fact]
    public void Scan_MissingDirectory_ReturnsEmptyWithMessage()
    {
        var result = PluginDiscovery.Scan(Path.Combine(root, "nonexistent"), "1.0.0");

        Assert.Empty(result.Modules);
        var skip = Assert.Single(result.Skipped);
        Assert.Contains("not found", skip);
        Assert.Empty(result.WebAssets);
    }

    [Fact]
    public void Scan_EmptyDirectory_ReturnsEmptyResult()
    {
        var result = PluginDiscovery.Scan(root, "1.0.0");

        Assert.Empty(result.Modules);
        Assert.Empty(result.Skipped);
        Assert.Empty(result.WebAssets);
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
    public void Scan_DirectoryNameMismatchingManifestId_Skips()
    {
        // Plugins/<Id>/ convention (decision 7): the static-serving URL is keyed by the
        // manifest id, so the directory name must match it (case-insensitively).
        CreatePluginDirectory("aaa-other", ValidManifest);

        var result = PluginDiscovery.Scan(root, "1.0.0");

        Assert.Empty(result.Modules);
        var skip = Assert.Single(result.Skipped);
        Assert.Contains("directory name 'aaa-other' does not match manifest id 'fake'", skip);
    }

    [Fact]
    public void Scan_DirectoryNameCaseVariantOfManifestId_Loads()
    {
        // Windows file-system semantics: Plugins/Sales with manifest id "sales" is the
        // shipped layout (task 05); the check is case-insensitive on purpose.
        CreatePluginDirectory("Fake", ValidManifest, copyTestAssembly: true);

        var result = PluginDiscovery.Scan(root, "1.0.0");

        Assert.Equal("fake", Assert.Single(result.Modules).Descriptor.Id);
        Assert.Empty(result.Skipped);
    }

    [Fact]
    public void Scan_HostVersionMismatch_Skips()
    {
        CreatePluginDirectory("fake", """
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
        CreatePluginDirectory("fake", ValidManifest);

        var result = PluginDiscovery.Scan(root, "1.0.0");

        Assert.Empty(result.Modules);
        var skip = Assert.Single(result.Skipped);
        Assert.Contains("entry assembly 'plugin.dll' not found", skip);
    }

    [Fact]
    public void Scan_ValidPlugin_LoadsModule()
    {
        CreatePluginDirectory("fake", ValidManifest, copyTestAssembly: true);

        var result = PluginDiscovery.Scan(root, "1.0.0");

        var module = Assert.Single(result.Modules);
        Assert.Equal("fake", module.Descriptor.Id);
        Assert.Equal("1.0.0", module.Descriptor.Version);
        Assert.Empty(result.Skipped);
        Assert.Empty(result.WebAssets);
    }

    [Fact]
    public void Scan_ModuleIdMismatchingManifest_Skips()
    {
        // Directory name matches the manifest id; the loaded assembly exposes a different
        // module id ("fake" vs manifest "other").
        CreatePluginDirectory("other", """
            { "id": "other", "version": "1.0.0", "hostVersionRange": "1.x", "entryAssembly": "plugin.dll" }
            """, copyTestAssembly: true);

        var result = PluginDiscovery.Scan(root, "1.0.0");

        Assert.Empty(result.Modules);
        var skip = Assert.Single(result.Skipped);
        Assert.Contains("does not match manifest id", skip);
    }

    [Fact]
    public void Scan_WebEntryPoint_Valid_ReturnsAssets()
    {
        var directory = CreatePluginDirectory("fake", ManifestWithWeb("web/index.js"), copyTestAssembly: true);
        CreateWebFile(directory, "index.js");

        var result = PluginDiscovery.Scan(root, "1.0.0");

        Assert.Single(result.Modules);
        Assert.Empty(result.Skipped);
        var assets = Assert.Single(result.WebAssets);
        Assert.Equal("fake", assets.ModuleId);
        Assert.Equal("index.js", assets.EntryPath);
        Assert.Equal(Path.GetFullPath(Path.Combine(directory, "web")), assets.WebDirectory);
    }

    [Fact]
    public void Scan_WebEntryPoint_NestedPath_KeepsRelativeEntryPath()
    {
        var directory = CreatePluginDirectory("fake", ManifestWithWeb("web/assets/app.js"), copyTestAssembly: true);
        CreateWebFile(directory, Path.Combine("assets", "app.js"));

        var result = PluginDiscovery.Scan(root, "1.0.0");

        var assets = Assert.Single(result.WebAssets);
        Assert.Equal("assets/app.js", assets.EntryPath);
    }

    [Fact]
    public void Scan_WebEntryPoint_FileMissing_Skips()
    {
        CreatePluginDirectory("fake", ManifestWithWeb("web/missing.js"), copyTestAssembly: true);

        var result = PluginDiscovery.Scan(root, "1.0.0");

        Assert.Empty(result.Modules);
        var skip = Assert.Single(result.Skipped);
        Assert.Contains("webEntryPoint 'web/missing.js' not found", skip);
    }

    [Fact]
    public void Scan_WebEntryPoint_Traversal_Skips()
    {
        CreatePluginDirectory("fake", ManifestWithWeb("web/../../secret.js"), copyTestAssembly: true);

        var result = PluginDiscovery.Scan(root, "1.0.0");

        Assert.Empty(result.Modules);
        var skip = Assert.Single(result.Skipped);
        Assert.Contains("must live inside the 'web' directory", skip);
    }

    [Fact]
    public void Scan_WebEntryPoint_OutsideWeb_Skips()
    {
        var directory = CreatePluginDirectory("fake", ManifestWithWeb("index.js"), copyTestAssembly: true);
        File.WriteAllText(Path.Combine(directory, "index.js"), "// outside web/");

        var result = PluginDiscovery.Scan(root, "1.0.0");

        Assert.Empty(result.Modules);
        var skip = Assert.Single(result.Skipped);
        Assert.Contains("must live inside the 'web' directory", skip);
    }

    [Fact]
    public void Scan_WebEntryPoint_AbsolutePath_Skips()
    {
        CreatePluginDirectory("fake", ManifestWithWeb("/absolute.js"), copyTestAssembly: true);

        var result = PluginDiscovery.Scan(root, "1.0.0");

        Assert.Empty(result.Modules);
        var skip = Assert.Single(result.Skipped);
        Assert.Contains("must be a relative path", skip);
    }

    [Fact]
    public void Scan_WebEntryPoint_Empty_Skips()
    {
        CreatePluginDirectory("fake", ManifestWithWeb(""), copyTestAssembly: true);

        var result = PluginDiscovery.Scan(root, "1.0.0");

        Assert.Empty(result.Modules);
        var skip = Assert.Single(result.Skipped);
        Assert.Contains("must not be empty", skip);
    }

    [Fact]
    public void Scan_WebEntryPoint_PathologicalValue_SkipsWithoutCrash()
    {
        // Decision 5 promise: discovery never crashes the host. A control character inside
        // webEntryPoint must yield a skip message — whether .NET rejects it during path
        // resolution (validation catch) or the file simply does not exist.
        CreatePluginDirectory("fake", ManifestWithWeb(@"web/\u0000index.js"), copyTestAssembly: true);

        var result = PluginDiscovery.Scan(root, "1.0.0");

        Assert.Empty(result.Modules);
        var skip = Assert.Single(result.Skipped);
        Assert.Contains("webEntryPoint", skip);
        Assert.Empty(result.WebAssets);
    }

    [Fact]
    public void Scan_WebAssetsNotLeakedWhenAssemblyLoadFails()
    {
        // Fail-soft invariant: web assets are advertised only for fully loaded modules.
        // A broken assembly after valid web validation must skip without leaking assets.
        var directory = CreatePluginDirectory("fake", ManifestWithWeb("web/index.js"), copyTestAssembly: false);
        CreateWebFile(directory, "index.js");
        File.WriteAllText(Path.Combine(directory, "plugin.dll"), "not a real assembly");

        var result = PluginDiscovery.Scan(root, "1.0.0");

        Assert.Empty(result.Modules);
        var skip = Assert.Single(result.Skipped);
        Assert.Contains("cannot load module", skip);
        Assert.Empty(result.WebAssets);
    }

    [Fact]
    public void LoadModules_FindsSingleFakeModuleInTestAssembly()
    {
        var found = PluginDiscovery.LoadModules(typeof(PluginDiscoveryTests).Assembly);

        var module = Assert.Single(found);
        Assert.Equal("fake", module.Descriptor.Id);
    }
}
