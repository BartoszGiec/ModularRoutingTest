using Microsoft.AspNetCore.Routing;

namespace ModularRouting.Contracts;

public static class ModuleEndpointExtensions
{
    /// <summary>Registers the module in the catalog and maps its endpoints. Endpoint-to-module
    /// mapping lives here (contract/DI), not in hard-coded middleware literals.</summary>
    public static IEndpointRouteBuilder MapModuleEndpoints(
        this IEndpointRouteBuilder endpoints,
        ModuleCatalog catalog,
        ModuleDescriptor descriptor,
        Action<IEndpointRouteBuilder> mapEndpoints)
    {
        catalog.Register(descriptor, mapEndpoints);
        mapEndpoints(endpoints);
        return endpoints;
    }
}