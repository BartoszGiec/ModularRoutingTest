using FluentMigrator;

namespace Api.Migrations;

[Migration(202612230002)]
public class CreateCustomers : Migration
{
    public override void Up()
    {
        Create.Table("Customers")
            .WithColumn("Id").AsInt32().Identity().PrimaryKey()
            .WithColumn("Name").AsString(200).NotNullable()
            .WithColumn("Email").AsString(200).NotNullable();

        Insert.IntoTable("Customers")
            .Row(new { Name = "Jan Kowalski", Email = "jan.kowalski@example.com" })
            .Row(new { Name = "Anna Nowak", Email = "anna.nowak@example.com" });
    }

    public override void Down()
    {
        Delete.Table("Customers");
    }
}