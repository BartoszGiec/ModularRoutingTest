using Microsoft.AspNetCore.Routing;
using ModularRouting.Contracts;

namespace Api.Tests;

public class ModuleEndpointExtensionsTests
{
    private static readonly ModuleDescriptor Customers = new("customers", "1.0.0");

    [Fact]
    public void MapModuleEndpoints_RegistersModuleAndInvokesMapping()
    {
        var catalog = new ModuleCatalog();
        var mapped = false;

        // The no-op mapping never touches the builder, so a null endpoint builder is safe here.
        ((IEndpointRouteBuilder)null!)
            .MapModuleEndpoints(catalog, Customers, _ => mapped = true);

        Assert.True(mapped);
        Assert.Equal(["customers"], catalog.Descriptors.Select(d => d.Id));
        Assert.Equal("customers", catalog.GetModuleIdForPath("/api/customers/1"));
    }

    [Fact]
    public void MapModuleEndpoints_DuplicateRegistration_Throws()
    {
        var catalog = new ModuleCatalog();
        catalog.Register(Customers, _ => { });
        var mapped = false;

        Assert.Throws<InvalidOperationException>(
            () => ((IEndpointRouteBuilder)null!)
                .MapModuleEndpoints(catalog, new ModuleDescriptor("customers", "2.0.0"), _ => mapped = true));

        // Registration fails fast: the mapping action must never run.
        Assert.False(mapped);
    }
}