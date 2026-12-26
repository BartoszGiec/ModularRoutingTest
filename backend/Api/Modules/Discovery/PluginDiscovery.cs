using System.Reflection;
using System.Text.Json;
using ModularRouting.Contracts;

namespace Api.Modules.Discovery;

/// <summary>Outcome of scanning the Plugins catalog: modules that passed validation and
/// can be registered, plus messages explaining every skipped candidate (decision 5:
/// fail-soft — discovery never crashes the host).</summary>
public sealed record PluginDiscoveryResult(IReadOnlyList<IModule> Modules, IReadOnlyList<string> Skipped);

public static class PluginDiscovery
{
    private const string ManifestFileName = "manifest.json";

    // Manifests use lowercase field names (id, version, ...); match them case-insensitively.
    private static readonly JsonSerializerOptions ManifestJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    /// <summary>Scans every subdirectory of <paramref name="pluginsPath"/> for a manifest,
    /// validates it (id format, host version range, entry assembly presence, duplicate ids)
    /// and loads the assembly's IModule implementation. Directories are visited in ordinal
    /// name order, so duplicate-id resolution is deterministic.</summary>
    public static PluginDiscoveryResult Scan(string pluginsPath, string hostVersion)
    {
        var modules = new List<IModule>();
        var skipped = new List<string>();

        if (!Directory.Exists(pluginsPath))
        {
            return new PluginDiscoveryResult(modules, [$"Plugins directory not found: {pluginsPath}"]);
        }

        var claimedIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (var directory in Directory
                     .GetDirectories(pluginsPath)
                     .OrderBy(d => Path.GetFileName(d), StringComparer.Ordinal))
        {
            var error = TryLoadModule(directory, hostVersion, claimedIds, out var module);
            if (error is null)
            {
                modules.Add(module!);
            }
            else
            {
                skipped.Add(error);
            }
        }

        return new PluginDiscoveryResult(modules, skipped);
    }

    /// <summary>Test seam: scans an already-loaded assembly for IModule implementations.
    /// Throws ReflectionTypeLoadException for broken assemblies and MissingMethodException
    /// for types without a parameterless constructor; the caller converts these into skip
    /// messages.</summary>
    public static IReadOnlyList<IModule> LoadModules(Assembly assembly) =>
        assembly
            .GetTypes()
            .Where(type => !type.IsAbstract && typeof(IModule).IsAssignableFrom(type))
            .Select(type => (IModule?)Activator.CreateInstance(type))
            .Where(module => module is not null)
            .Cast<IModule>()
            .ToList();

    // Returns a message explaining why the module was skipped, or null when the module
    // loaded successfully (out parameter). Ids claimed before a load failure are released.
    private static string? TryLoadModule(
        string directory,
        string hostVersion,
        HashSet<string> claimedIds,
        out IModule? module)
    {
        module = null;
        var name = Path.GetFileName(directory);

        string Fail(string message) => $"'{name}': {message}";

        string FailAfterClaim(string moduleId, string message)
        {
            claimedIds.Remove(moduleId);
            return Fail(message);
        }

        var manifestPath = Path.Combine(directory, ManifestFileName);
        if (!File.Exists(manifestPath))
        {
            return Fail($"missing {ManifestFileName} — module skipped.");
        }

        PluginManifest? manifest;
        try
        {
            manifest = JsonSerializer.Deserialize<PluginManifest>(
                File.ReadAllText(manifestPath), ManifestJsonOptions);
        }
        catch (JsonException)
        {
            return Fail($"invalid {ManifestFileName} — module skipped.");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Fail($"cannot read {ManifestFileName} ({exception.GetType().Name}) — module skipped.");
        }

        if (manifest is null
            || string.IsNullOrWhiteSpace(manifest.Id)
            || string.IsNullOrWhiteSpace(manifest.Version)
            || string.IsNullOrWhiteSpace(manifest.HostVersionRange)
            || string.IsNullOrWhiteSpace(manifest.EntryAssembly))
        {
            return Fail("manifest requires id, version, hostVersionRange and entryAssembly — module skipped.");
        }

        if (!ModuleDescriptor.IsValidId(manifest.Id))
        {
            return Fail($"id '{manifest.Id}' is not a valid single path segment — module skipped.");
        }

        if (!HostVersionMatcher.IsCompatible(hostVersion, manifest.HostVersionRange))
        {
            return Fail($"host version {hostVersion} does not match required range '{manifest.HostVersionRange}' — module skipped.");
        }

        var assemblyPath = Path.Combine(directory, manifest.EntryAssembly);
        if (!File.Exists(assemblyPath))
        {
            return Fail($"entry assembly '{manifest.EntryAssembly}' not found — module skipped.");
        }

        if (!claimedIds.Add(manifest.Id))
        {
            return Fail($"module id '{manifest.Id}' is already claimed by another plugin — module skipped.");
        }

        try
        {
            var assembly = Assembly.LoadFrom(assemblyPath);
            var found = LoadModules(assembly);

            if (found.Count == 0)
            {
                return FailAfterClaim(manifest.Id, "assembly exposes no IModule type — module skipped.");
            }

            if (found.Count > 1)
            {
                return FailAfterClaim(manifest.Id, $"assembly exposes {found.Count} IModule types (expected exactly one) — module skipped.");
            }

            if (!string.Equals(found[0].Descriptor.Id, manifest.Id, StringComparison.Ordinal))
            {
                return FailAfterClaim(manifest.Id, $"module id '{found[0].Descriptor.Id}' does not match manifest id '{manifest.Id}' — module skipped.");
            }

            module = found[0];
            return null;
        }
        catch (Exception exception)
        {
            // Plugin isolation (decision 5): any failure while loading or instantiating a
            // candidate module — bad image, broken type graph, throwing constructor, IO —
            // skips that module with a message instead of crashing the host at startup.
            return FailAfterClaim(manifest.Id, $"cannot load module '{manifest.EntryAssembly}' ({exception.GetType().Name}) — module skipped.");
        }
    }
}
