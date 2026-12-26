using Api.Customers;
using Api.Modules;
using Api.Products;
using ModularRouting.Contracts;
using Sales;

namespace Api.Tests;

public class ModuleRegistrationTests
{
    // The "discovered plugins" are real module types on purpose: the test assembly must keep
    // exactly one IModule (FakePluginModule in PluginDiscoveryTests), because discovery loads
    // the test assembly itself into fake plugin directories and rejects assemblies that
    // expose more than one IModule.

    [Fact]
    public void FilterCollisions_ExcludesIdAlreadyRegistered_KeepsOrderAndInstances()
    {
        var sales = new SalesModule();
        var discovered = new IModule[] { new CustomersModule(), sales };

        var registerable = ModuleRegistration.FilterCollisions(["customers"], discovered);

        // Ordinal collision with the built-in id; the survivor keeps its instance identity
        // (Program.cs logs exclusions by reference) and the input order.
        Assert.Same(sales, Assert.Single(registerable));
    }

    [Fact]
    public void FilterCollisions_NoRegisteredIds_KeepsEverything()
    {
        var discovered = new IModule[] { new SalesModule(), new ProductsModule() };

        var registerable = ModuleRegistration.FilterCollisions([], discovered);

        Assert.Equal(["sales", "products"], registerable.Select(module => module.Descriptor.Id));
    }

    [Fact]
    public void FilterCollisions_AllColliding_ReturnsEmpty()
    {
        var discovered = new IModule[] { new CustomersModule(), new ProductsModule() };

        var registerable = ModuleRegistration.FilterCollisions(["customers", "products"], discovered);

        Assert.Empty(registerable);
    }

    [Fact]
    public void FilterCollisions_DoesNotDeduplicateDiscoveredAgainstDiscovered()
    {
        var first = new SalesModule();
        var second = new SalesModule();

        var registerable = ModuleRegistration.FilterCollisions([], new IModule[] { first, second });

        // Deduplication among discovered modules is not this filter's responsibility: both
        // instances survive, in input order, by reference identity.
        Assert.Equal(2, registerable.Count);
        Assert.Same(first, registerable[0]);
        Assert.Same(second, registerable[1]);
    }

    [Fact]
    public void FilterCollisions_NullArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(
            () => ModuleRegistration.FilterCollisions(null!, [new SalesModule()]));
        Assert.Throws<ArgumentNullException>(
            () => ModuleRegistration.FilterCollisions(["x"], null!));
    }
}
