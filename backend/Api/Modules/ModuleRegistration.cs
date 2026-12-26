using ModularRouting.Contracts;

namespace Api.Modules;

/// <summary>Host-side registration helpers (task 07). Pure seams, unit-testable without a
/// running host or database.</summary>
public static class ModuleRegistration
{
    /// <summary>Splits discovered modules into those whose id collides with an id the host
    /// already registered (built-ins) and those that can be registered. Comparison is
    /// ordinal, matching <see cref="ModuleCatalog.Register"/> and the discovery id rules.
    /// Filtering is against registeredIds only — discovered modules that share an id with
    /// each other are all kept. The result keeps the input order and the original instances
    /// (reference equality), so the caller can derive the excluded modules as
    /// <c>discovered.Where(module => !registerable.Contains(module))</c> and log each one
    /// (Program.cs does exactly that).</summary>
    public static IReadOnlyList<IModule> FilterCollisions(
        IReadOnlyCollection<string> registeredIds,
        IReadOnlyList<IModule> discovered)
    {
        ArgumentNullException.ThrowIfNull(registeredIds);
        ArgumentNullException.ThrowIfNull(discovered);

        var claimed = new HashSet<string>(registeredIds, StringComparer.Ordinal);
        return discovered.Where(module => !claimed.Contains(module.Descriptor.Id)).ToList();
    }
}
