namespace Api.Modules;

public interface IModuleStatusRepository
{
    IReadOnlyList<ModuleStatus> GetAll();

    bool IsEnabled(string id);

    bool SetEnabled(string id, bool isEnabled);

    /// <summary>Startup upsert (decision 13): inserts a row for every id that has none,
    /// disabled by default (fail-closed, decision 14). Existing rows are never modified —
    /// an administrator's enable/disable choice survives restarts.</summary>
    void InsertMissing(IReadOnlyList<string> ids);
}