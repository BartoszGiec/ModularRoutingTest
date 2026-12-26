using System.Reflection;
using System.Text.Json;
using ModularRouting.Contracts;

namespace Api.Modules.Discovery;

/// <summary>Outcome of scanning the Plugins catalog: modules that passed validation and
/// can be registered, plus messages explaining every skipped candidate (decision 5:
/// fail-soft — discovery never crashes the host). WebAssets lists the frontend entry
/// modules of discovered plugins that declared a valid "webEntryPoint" (decision 18).</summary>
public sealed record PluginDiscoveryResult(
    IReadOnlyList<IModule> Modules,
    IReadOnlyList<string> Skipped,
    IReadOnlyList<PluginWebAssets> WebAssets);

/// <summary>Frontend assets of a discovered module (decision 18): the web root directory
/// on disk plus the plugin-directory-relative, slash-separated entry path under it
/// (e.g. "index.js"). The host composes the public URL under its static request path.</summary>
public sealed record PluginWebAssets(string ModuleId, string EntryPath, string WebDirectory);

public static class PluginDiscovery
{
    private const string ManifestFileName = "manifest.json";

    // Manifests use lowercase field names (id, version, ...); match them case-insensitively.
    private static readonly JsonSerializerOptions ManifestJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    /// <summary>Scans every subdirectory of <paramref name="pluginsPath"/> for a manifest,
    /// validates it (id format, directory-name convention, host version range, entry assembly
    /// presence, web entry point, duplicate ids) and loads the assembly's IModule
    /// implementation. Directories are visited in ordinal name order, so duplicate-id
    /// resolution is deterministic.</summary>
    public static PluginDiscoveryResult Scan(string pluginsPath, string hostVersion)
    {
        var modules = new List<IModule>();
        var skipped = new List<string>();
        var webAssets = new List<PluginWebAssets>();

        if (!Directory.Exists(pluginsPath))
        {
            return new PluginDiscoveryResult(
                modules,
                [$"Plugins directory not found: {pluginsPath}"],
                webAssets);
        }

        var claimedIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (var directory in Directory
                     .GetDirectories(pluginsPath)
                     .OrderBy(d => Path.GetFileName(d), StringComparer.Ordinal))
        {
            var error = TryLoadModule(directory, hostVersion, claimedIds, out var module, out var moduleWebAssets);
            if (error is null)
            {
                modules.Add(module!);
                if (moduleWebAssets is not null)
                {
                    webAssets.Add(moduleWebAssets);
                }
            }
            else
            {
                skipped.Add(error);
            }
        }

        return new PluginDiscoveryResult(modules, skipped, webAssets);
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
    // loaded successfully (out parameters). Ids claimed before a load failure are released.
    private static string? TryLoadModule(
        string directory,
        string hostVersion,
        HashSet<string> claimedIds,
        out IModule? module,
        out PluginWebAssets? webAssets)
    {
        module = null;
        webAssets = null;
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

        // Plugins/<Id>/ convention (decision 7): the static-serving URL is keyed by the
        // manifest id, so a mismatching directory name is a broken convention, not a
        // cosmetic one (task 04 deferral, enforced here). Comparison is case-insensitive
        // to match Windows file-system semantics (Plugins/Sales vs manifest id "sales");
        // duplicate ids across case-variant directories stay blocked by claimedIds below.
        if (!string.Equals(name, manifest.Id, StringComparison.OrdinalIgnoreCase))
        {
            return Fail($"directory name '{name}' does not match manifest id '{manifest.Id}' — module skipped.");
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

        if (manifest.WebEntryPoint is not null)
        {
            try
            {
                if (ValidateWebEntryPoint(directory, manifest.Id, manifest.WebEntryPoint, out webAssets) is string webError)
                {
                    return Fail(webError);
                }
            }
            catch (Exception exception)
            {
                // Decision 5: pathological manifest values (e.g. control characters inside
                // webEntryPoint) must skip the module, never crash discovery at startup.
                return Fail($"cannot validate webEntryPoint ({exception.GetType().Name}) — module skipped.");
            }
        }

        // Defense in depth: the directory-name rule above makes duplicate ids unreachable on
        // a case-insensitive file system; claimedIds still guards case-variant directory
        // names on case-sensitive ones (e.g. "fake" and "Fake" both matching id "fake").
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

    // Validates a manifest "webEntryPoint" (decision 18): relative, inside the "web"
    // directory, existing on disk. On success, out assets carries the module id, the
    // slash-separated entry path relative to the web root and the resolved web directory.
    private static string? ValidateWebEntryPoint(
        string directory,
        string manifestId,
        string entry,
        out PluginWebAssets? assets)
    {
        assets = null;

        if (string.IsNullOrWhiteSpace(entry))
        {
            return "webEntryPoint must not be empty — module skipped.";
        }

        if (Path.IsPathRooted(entry))
        {
            return $"webEntryPoint '{entry}' must be a relative path — module skipped.";
        }

        var webRoot = Path.GetFullPath(Path.Combine(directory, "web"));
        var fullPath = Path.GetFullPath(Path.Combine(directory, entry.Replace('/', Path.DirectorySeparatorChar)));

        if (!fullPath.StartsWith(webRoot + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            return $"webEntryPoint '{entry}' must live inside the 'web' directory — module skipped.";
        }

        if (!File.Exists(fullPath))
        {
            return $"webEntryPoint '{entry}' not found — module skipped.";
        }

        var entryPath = Path.GetRelativePath(webRoot, fullPath).Replace(Path.DirectorySeparatorChar, '/');
        assets = new PluginWebAssets(manifestId, entryPath, webRoot);
        return null;
    }
}
