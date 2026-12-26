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

        var summaries = ModuleSummaries.Merge(rows, ["customers", "products"], NoEntryPoints);

        Assert.Equal(
            new[]
            {
                new ModuleSummary("customers", true, null, true),
                new ModuleSummary("products", false, null, true),
            },
            summaries);
    }

    [Fact]
    public void Merge_OrphanRow_FlaggedNotDetected()
    {
        // Task 08 (decision 12): a Modules row outside the registered set is an orphan —
        // e.g. the seeded 'demo' row: migration 202612230001 seeds it, but the host never
        // registers a 'demo' module. The row keeps its stored status, but IsDetected=false
        // tells the admin panel it is stale.
        var rows = new[] { new ModuleStatus("demo", true), new ModuleStatus("customers", true) };

        var summaries = ModuleSummaries.Merge(rows, ["customers"], NoEntryPoints);

        Assert.Equal(
            new[]
            {
                new ModuleSummary("demo", true, null, false),
                new ModuleSummary("customers", true, null, true),
            },
            summaries);
    }

    [Fact]
    public void Merge_DiscoveredWithoutRow_AppendedDisabledAndDetected()
    {
        // Fail-closed (decision 14): a registered id without a Modules row is disabled.
        // Since task 07 the startup upsert (decision 13) creates the row, so this append is
        // defense in depth (e.g. a row deleted manually between startups). The appended id
        // is registered by definition, so IsDetected=true.
        var rows = new[] { new ModuleStatus("customers", true) };
        var entryPoints = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["sales"] = "/modules-static/sales/index.js",
        };

        var summaries = ModuleSummaries.Merge(rows, ["customers", "sales"], entryPoints);

        Assert.Equal(
            new[]
            {
                new ModuleSummary("customers", true, null, true),
                new ModuleSummary("sales", false, "/modules-static/sales/index.js", true),
            },
            summaries);
    }

    [Fact]
    public void Merge_RegisteredIdCaseSensitivity_Ordinal()
    {
        // Merge compares ids ordinally (as does the registered-id set built in Program.cs):
        // a row that differs only by case is a different id — and an orphan. SQL-side lookups
        // (SetEnabled, InsertMissing) follow the database collation instead, so on a
        // case-insensitive database a "Sales" row could still be PATCHed as "sales".
        var rows = new[] { new ModuleStatus("Sales", true) };

        var summaries = ModuleSummaries.Merge(rows, ["sales"], NoEntryPoints);

        Assert.Equal(2, summaries.Count);
        Assert.False(Assert.Single(summaries, s => s.Id == "Sales").IsDetected);
        Assert.True(Assert.Single(summaries, s => s.Id == "sales").IsDetected);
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
        Assert.True(summary.IsDetected);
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
