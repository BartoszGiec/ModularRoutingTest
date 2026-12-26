using Microsoft.AspNetCore.Routing;

namespace ModularRouting.Contracts;

/// <summary>Registry of modules known to the host. Replaces hard-coded module literals:
/// the status middleware asks the catalog which module owns a request path.</summary>
public sealed class ModuleCatalog
{
    private readonly List<ModuleEntry> entries = [];

    public IReadOnlyList<ModuleDescriptor> Descriptors => entries.ConvertAll(e => e.Descriptor);

    public void Register(ModuleDescriptor descriptor, Action<IEndpointRouteBuilder> mapEndpoints)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        ArgumentNullException.ThrowIfNull(mapEndpoints);

        // Full id format rules arrive with the plugin manifest (task 04); here we only
        // enforce what path-segment matching requires.
        if (string.IsNullOrWhiteSpace(descriptor.Id)
            || descriptor.Id.Contains('/')
            || descriptor.Id.Any(char.IsWhiteSpace))
        {
            throw new ArgumentException(
                $"Module id '{descriptor.Id}' must be a non-empty path segment without whitespace.",
                nameof(descriptor));
        }

        if (entries.Any(e => e.Descriptor.Id == descriptor.Id))
        {
            throw new InvalidOperationException($"Module '{descriptor.Id}' is already registered.");
        }

        entries.Add(new ModuleEntry(descriptor, mapEndpoints));
    }

    /// <summary>Returns the module id owning the request path, or null when no registered
    /// module owns it. Module endpoints live under /api/{id}/... — the convention the
    /// blocking middleware has always used; comparison is ordinal, like the literal version.</summary>
    public string? GetModuleIdForPath(string? path)
    {
        var segments = path?.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments is { Length: >= 2 } && segments[0] == "api")
        {
            return entries.FirstOrDefault(e => e.Descriptor.Id == segments[1])?.Descriptor.Id;
        }

        return null;
    }

    private sealed record ModuleEntry(ModuleDescriptor Descriptor, Action<IEndpointRouteBuilder> MapEndpoints);
}