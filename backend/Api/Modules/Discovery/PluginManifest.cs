namespace Api.Modules.Discovery;

/// <summary>DTO for `Plugins/&lt;Id&gt;/manifest.json` (decision 5). All fields are required;
/// an invalid or incomplete manifest skips the module with a message (fail-soft).</summary>
public sealed class PluginManifest
{
    public string? Id { get; set; }

    public string? Version { get; set; }

    public string? HostVersionRange { get; set; }

    public string? EntryAssembly { get; set; }

    /// <summary>Optional plugin-directory-relative path to the frontend entry module,
    /// e.g. "web/index.js" (decision 18, task 06). When present it must live inside the
    /// "web" directory and exist on disk; discovery then exposes the module's assets for
    /// static serving under /modules-static/&lt;id&gt;/. An invalid value skips the module
    /// like any other manifest validation failure (decision 5).</summary>
    public string? WebEntryPoint { get; set; }
}
