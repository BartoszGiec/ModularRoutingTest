namespace ModularRouting.Contracts;

/// <summary>Identifies a module registered with the host. Version is carried for the
/// host-version matcher introduced with plugin discovery (milestone_02, task 04).</summary>
public record ModuleDescriptor(string Id, string Version)
{
    /// <summary>Id must be a single URL path segment: non-empty, without slashes and
    /// whitespace. Shared by the catalog and plugin discovery so both enforce the same rules.</summary>
    public static bool IsValidId(string? id) =>
        !string.IsNullOrWhiteSpace(id) && !id!.Contains('/') && !id.Any(char.IsWhiteSpace);
}
