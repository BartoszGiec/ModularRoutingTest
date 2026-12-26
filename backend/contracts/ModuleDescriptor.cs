namespace ModularRouting.Contracts;

/// <summary>Identifies a module registered with the host. Version is carried for the
/// host-version matcher introduced with plugin discovery (milestone_02, task 04).</summary>
public record ModuleDescriptor(string Id, string Version);