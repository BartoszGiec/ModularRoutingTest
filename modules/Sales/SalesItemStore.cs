using Microsoft.Data.SqlClient;

namespace Sales;

/// <summary>Minimal data access for the plugin's own SalesItems table. The connection string
/// comes from a factory (host configuration) because the plugin is not registered in host DI.</summary>
public sealed class SalesItemStore(Func<string> connectionStringFactory)
{
    public IReadOnlyList<SalesItem> GetAll()
    {
        using var connection = new SqlConnection(connectionStringFactory());
        using var command = new SqlCommand("SELECT Id, Name, Price FROM SalesItems ORDER BY Id", connection);
        connection.Open();
        using var reader = command.ExecuteReader();

        var items = new List<SalesItem>();
        while (reader.Read())
        {
            items.Add(new SalesItem(reader.GetInt32(0), reader.GetString(1), reader.GetDecimal(2)));
        }

        return items;
    }

    public SalesItem? Get(int id)
    {
        using var connection = new SqlConnection(connectionStringFactory());
        using var command = new SqlCommand("SELECT Id, Name, Price FROM SalesItems WHERE Id = @id", connection);
        command.Parameters.AddWithValue("@id", id);
        connection.Open();
        using var reader = command.ExecuteReader();

        return reader.Read()
            ? new SalesItem(reader.GetInt32(0), reader.GetString(1), reader.GetDecimal(2))
            : null;
    }

    public SalesItem Add(string name, decimal price)
    {
        using var connection = new SqlConnection(connectionStringFactory());
        using var command = new SqlCommand(
            "INSERT INTO SalesItems (Name, Price) OUTPUT INSERTED.Id VALUES (@name, @price);",
            connection);
        command.Parameters.AddWithValue("@name", name);
        command.Parameters.AddWithValue("@price", price);
        connection.Open();

        var id = (int)command.ExecuteScalar();
        return new SalesItem(id, name, price);
    }
}
