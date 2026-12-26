using FluentMigrator;

namespace Sales.Migrations;

// The host's FluentMigrator runner executes module migrations at install time (decision 9,
// task 07); the module never runs a runner of its own. The id is deliberately different from
// the host migrations (20261223000x) — the FluentMigrator Version table is shared.
[Migration(202612260001)]
public class CreateSalesItems : Migration
{
    public override void Up()
    {
        Create.Table("SalesItems")
            .WithColumn("Id").AsInt32().Identity().PrimaryKey()
            .WithColumn("Name").AsString(200).NotNullable()
            .WithColumn("Price").AsDecimal(18, 2).NotNullable();

        Insert.IntoTable("SalesItems")
            .Row(new { Name = "Usługa konsultingu", Price = 500.00m })
            .Row(new { Name = "Licencja roczna", Price = 1200.00m });
    }

    public override void Down()
    {
        Delete.Table("SalesItems");
    }
}
