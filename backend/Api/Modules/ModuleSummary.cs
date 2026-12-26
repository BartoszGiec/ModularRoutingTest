namespace Api.Modules;

/// <summary>Response item of GET /api/modules (decision 18): a Modules-table status merged
/// with plugin discovery. WebEntryPoint is the public URL of the module's frontend entry
/// module, or null when the plugin declares no valid web assets. IsDetected (task 08,
/// decision 12) says whether the host registers the module in this run (built-in or
/// collision-free plugin); a Modules row outside the registered set is an orphan (e.g. the
/// seeded 'demo' row — migration 202612230001 seeds it, but the host never registers a
/// 'demo' module; demo lives only as a static frontend module). Installation state is
/// deliberately not
/// stored: module migrations run at startup and a failure aborts the host (fail-fast), so
/// every detected module is installed by the time the API answers.</summary>
public sealed record ModuleSummary(string Id, bool IsEnabled, string? WebEntryPoint, bool IsDetected);

public static class ModuleSummaries
{
    /// <summary>Merges Modules-table rows with the ids the host registers in this run
    /// (built-ins plus collision-free discovered plugins; task 08). Rows keep their stored
    /// status and get IsDetected from the registered set — a row outside it is an orphan.
    /// Registered ids without a row are appended as disabled (fail-closed, decision 14;
    /// defense in depth since the task-07 upsert creates a row for every registered module).
    /// Entry points are attached by id to whichever summary exists for the module.</summary>
    public static IReadOnlyList<ModuleSummary> Merge(
        IReadOnlyList<ModuleStatus> rows,
        IReadOnlyList<string> registeredIds,
        IReadOnlyDictionary<string, string> webEntryPoints)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(registeredIds);
        ArgumentNullException.ThrowIfNull(webEntryPoints);

        var registered = new HashSet<string>(registeredIds, StringComparer.Ordinal);
        var summaries = new List<ModuleSummary>(rows.Count + registeredIds.Count);
        var rowIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (var row in rows)
        {
            rowIds.Add(row.Id);
            summaries.Add(new ModuleSummary(
                row.Id,
                row.IsEnabled,
                webEntryPoints.GetValueOrDefault(row.Id),
                registered.Contains(row.Id)));
        }

        foreach (var id in registeredIds)
        {
            if (rowIds.Contains(id))
            {
                continue;
            }

            summaries.Add(new ModuleSummary(id, false, webEntryPoints.GetValueOrDefault(id), true));
        }

        return summaries;
    }
}
