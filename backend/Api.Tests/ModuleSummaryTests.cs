using Api.Modules;

namespace Api.Tests;

public class ModuleSummaryTests
{
    private static readonly IReadOnlyDictionary<string, string> NoEntryPoints =
        new Dictionary<string, string>(StringComparer.Ordinal);

    [Fact]
    public void Merge_RowsKeepStoredStatus()
    {
        var rows = new[] { new ModuleStatus("customers", true), new ModuleStatus("products", false) };

        var summaries = ModuleSummaries.Merge(rows, [], NoEntryPoints);

        Assert.Equal(
            new[]
            {
                new ModuleSummary("customers", true, null),
                new ModuleSummary("products", false, null),
            },
            summaries);
    }

    [Fact]
    public void Merge_DiscoveredWithoutRow_AppendedDisabled()
    {
        // Fail-closed (decision 14): a discovered plugin without a Modules row is disabled.
        // Since task 07 the startup upsert (decision 13) creates the row, so this append is
        // defense in depth (e.g. a row deleted manually between startups).
        var rows = new[] { new ModuleStatus("customers", true) };
        var entryPoints = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["sales"] = "/modules-static/sales/index.js",
        };

        var summaries = ModuleSummaries.Merge(rows, ["customers", "sales"], entryPoints);

        Assert.Equal(
            new[]
            {
                new ModuleSummary("customers", true, null),
                new ModuleSummary("sales", false, "/modules-static/sales/index.js"),
            },
            summaries);
    }

    [Fact]
    public void Merge_EntryPointAttachedToRowedModule()
    {
        var rows = new[] { new ModuleStatus("sales", true) };
        var entryPoints = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["sales"] = "/modules-static/sales/index.js",
        };

        var summaries = ModuleSummaries.Merge(rows, ["sales"], entryPoints);

        var summary = Assert.Single(summaries);
        Assert.Equal("sales", summary.Id);
        Assert.True(summary.IsEnabled);
        Assert.Equal("/modules-static/sales/index.js", summary.WebEntryPoint);
    }

    [Fact]
    public void Merge_EmptyInputs_ReturnEmpty()
    {
        Assert.Empty(ModuleSummaries.Merge([], [], NoEntryPoints));
    }

    [Fact]
    public void Merge_NullArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => ModuleSummaries.Merge(null!, [], NoEntryPoints));
        Assert.Throws<ArgumentNullException>(() => ModuleSummaries.Merge([], null!, NoEntryPoints));
        Assert.Throws<ArgumentNullException>(() => ModuleSummaries.Merge([], [], null!));
    }
}
