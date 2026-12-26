namespace Api.Modules;

/// <summary>Response item of GET /api/modules (decision 18): a Modules-table status merged
/// with plugin discovery. WebEntryPoint is the public URL of the module's frontend entry
/// module, or null when the plugin declares no valid web assets.</summary>
public sealed record ModuleSummary(string Id, bool IsEnabled, string? WebEntryPoint);

public static class ModuleSummaries
{
    /// <summary>Merges Modules-table rows with discovered plugin ids. Rows keep their stored
    /// status; discovered ids without a row are appended as disabled (fail-closed, decision
    /// 14). Since task 07 the startup upsert (decision 13) creates a row for every registered
    /// module, so the append is defense in depth. Entry points are attached by id to whichever
    /// summary exists for the module.</summary>
    public static IReadOnlyList<ModuleSummary> Merge(
        IReadOnlyList<ModuleStatus> rows,
        IReadOnlyList<string> discoveredIds,
        IReadOnlyDictionary<string, string> webEntryPoints)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(discoveredIds);
        ArgumentNullException.ThrowIfNull(webEntryPoints);

        var summaries = new List<ModuleSummary>(rows.Count + discoveredIds.Count);
        var rowIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (var row in rows)
        {
            rowIds.Add(row.Id);
            summaries.Add(new ModuleSummary(row.Id, row.IsEnabled, webEntryPoints.GetValueOrDefault(row.Id)));
        }

        foreach (var id in discoveredIds)
        {
            if (rowIds.Contains(id))
            {
                continue;
            }

            summaries.Add(new ModuleSummary(id, false, webEntryPoints.GetValueOrDefault(id)));
        }

        return summaries;
    }
}
