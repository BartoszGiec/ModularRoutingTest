namespace Api.Modules;

public interface IModuleStatusRepository
{
    IReadOnlyList<ModuleStatus> GetAll();

    bool IsEnabled(string id);

    bool SetEnabled(string id, bool isEnabled);
}