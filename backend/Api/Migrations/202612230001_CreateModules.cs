using FluentMigrator;

namespace Api.Migrations;

[Migration(202612230001)]
public class CreateModules : Migration
{
    public override void Up()
    {
        Create.Table("Modules")
            .WithColumn("Name").AsString(50).NotNullable().PrimaryKey()
            .WithColumn("IsEnabled").AsBoolean().NotNullable().WithDefaultValue(true);

        Insert.IntoTable("Modules")
            .Row(new { Name = "demo", IsEnabled = true })
            .Row(new { Name = "customers", IsEnabled = true })
            .Row(new { Name = "products", IsEnabled = true });
    }

    public override void Down()
    {
        Delete.Table("Modules");
    }
}