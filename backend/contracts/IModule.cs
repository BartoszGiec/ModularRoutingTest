using Microsoft.AspNetCore.Routing;

namespace ModularRouting.Contracts;

/// <summary>Entry point of a module. Built-in modules and plugin modules (discovered from
/// the Plugins catalog: manifest.json + entry assembly) register through this same contract.</summary>
public interface IModule
{
    /// <summary>Module identity. Convention: the module's endpoints live under
    /// /api/{id}/... — the status middleware matches request paths against the id.</summary>
    ModuleDescriptor Descriptor { get; }

    void MapEndpoints(IEndpointRouteBuilder endpoints);
}
