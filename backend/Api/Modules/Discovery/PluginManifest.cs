namespace Api.Modules.Discovery;

/// <summary>DTO for `Plugins/&lt;Id&gt;/manifest.json` (decision 5). All fields are required;
/// an invalid or incomplete manifest skips the module with a message (fail-soft).</summary>
public sealed class PluginManifest
{
    public string? Id { get; set; }

    public string? Version { get; set; }

    public string? HostVersionRange { get; set; }

    public string? EntryAssembly { get; set; }
}
