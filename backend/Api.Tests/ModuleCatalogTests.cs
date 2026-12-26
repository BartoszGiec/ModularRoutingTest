using Microsoft.AspNetCore.Routing;
using ModularRouting.Contracts;

namespace Api.Tests;

public class ModuleCatalogTests
{
    private static readonly ModuleDescriptor Customers = new("customers", "1.0.0");
    private static readonly ModuleDescriptor Products = new("products", "1.0.0");

    private static void Noop(IEndpointRouteBuilder _)
    {
    }

    private static ModuleCatalog CatalogWith(params ModuleDescriptor[] descriptors)
    {
        var catalog = new ModuleCatalog();
        foreach (var descriptor in descriptors)
        {
            catalog.Register(descriptor, Noop);
        }

        return catalog;
    }

    [Fact]
    public void Register_ListsDescriptors()
    {
        var catalog = CatalogWith(Customers, Products);

        Assert.Equal(["customers", "products"], catalog.Descriptors.Select(d => d.Id));
    }

    [Fact]
    public void Register_DuplicateId_Throws()
    {
        var catalog = CatalogWith(Customers);

        var exception = Assert.Throws<InvalidOperationException>(
            () => catalog.Register(new ModuleDescriptor("customers", "2.0.0"), Noop));

        Assert.Contains("already registered", exception.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("api/customers")]
    [InlineData("customers products")]
    [InlineData("customers\tproducts")]
    public void Register_InvalidId_Throws(string id)
    {
        var catalog = new ModuleCatalog();

        Assert.Throws<ArgumentException>(() => catalog.Register(new ModuleDescriptor(id, "1.0.0"), Noop));
    }

    [Fact]
    public void Register_NullDescriptorOrMapping_Throws()
    {
        var catalog = new ModuleCatalog();

        Assert.Throws<ArgumentNullException>(() => catalog.Register(null!, Noop));
        Assert.Throws<ArgumentNullException>(() => catalog.Register(Customers, null!));
    }

    [Theory]
    [InlineData("/api/customers", "customers")]
    [InlineData("/api/customers/5", "customers")]
    [InlineData("/api/customers/", "customers")]
    [InlineData("/api/products", "products")]
    public void GetModuleIdForPath_MatchesRegisteredModule(string path, string expected)
    {
        var catalog = CatalogWith(Customers, Products);

        Assert.Equal(expected, catalog.GetModuleIdForPath(path));
    }

    [Theory]
    [InlineData("/api/customersX")]
    [InlineData("/api/modules")]
    [InlineData("/api/health")]
    [InlineData("/api")]
    [InlineData("/")]
    [InlineData("/customers")]
    [InlineData("")]
    [InlineData(null)]
    public void GetModuleIdForPath_ReturnsNullForUnregisteredPath(string? path)
    {
        var catalog = CatalogWith(Customers, Products);

        Assert.Null(catalog.GetModuleIdForPath(path));
    }

    [Fact]
    public void GetModuleIdForPath_IsCaseSensitive()
    {
        var catalog = CatalogWith(Customers);

        Assert.Null(catalog.GetModuleIdForPath("/API/customers"));
    }

    [Fact]
    public void GetModuleIdForPath_EmptyCatalog_AlwaysNull()
    {
        var catalog = new ModuleCatalog();

        Assert.Null(catalog.GetModuleIdForPath("/api/customers"));
    }
}