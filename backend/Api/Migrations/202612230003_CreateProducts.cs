using FluentMigrator;

namespace Api.Migrations;

[Migration(202612230003)]
public class CreateProducts : Migration
{
    public override void Up()
    {
        Create.Table("Products")
            .WithColumn("Id").AsInt32().Identity().PrimaryKey()
            .WithColumn("Name").AsString(200).NotNullable()
            .WithColumn("Price").AsDecimal(18, 2).NotNullable();

        Insert.IntoTable("Products")
            .Row(new { Name = "Monitor 27 cali", Price = 1299.99m })
            .Row(new { Name = "Klawiatura mechaniczna", Price = 249.50m });
    }

    public override void Down()
    {
        Delete.Table("Products");
    }
}