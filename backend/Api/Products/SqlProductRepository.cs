using Microsoft.Data.SqlClient;

namespace Api.Products;

public class SqlProductRepository(string connectionString) : IProductRepository
{
    public IReadOnlyList<Product> GetAll()
    {
        using var connection = new SqlConnection(connectionString);
        using var command = new SqlCommand("SELECT Id, Name, Price FROM Products ORDER BY Id", connection);
        connection.Open();
        using var reader = command.ExecuteReader();

        var products = new List<Product>();
        while (reader.Read())
        {
            products.Add(new Product(reader.GetInt32(0), reader.GetString(1), reader.GetDecimal(2)));
        }

        return products;
    }

    public Product? GetById(int id)
    {
        using var connection = new SqlConnection(connectionString);
        using var command = new SqlCommand("SELECT Id, Name, Price FROM Products WHERE Id = @id", connection);
        command.Parameters.AddWithValue("@id", id);
        connection.Open();
        using var reader = command.ExecuteReader();

        return reader.Read()
            ? new Product(reader.GetInt32(0), reader.GetString(1), reader.GetDecimal(2))
            : null;
    }

    public Product Add(string name, decimal price)
    {
        using var connection = new SqlConnection(connectionString);
        using var command = new SqlCommand(
            "INSERT INTO Products (Name, Price) OUTPUT INSERTED.Id VALUES (@name, @price);",
            connection);
        command.Parameters.AddWithValue("@name", name);
        command.Parameters.AddWithValue("@price", price);
        connection.Open();

        var id = (int)command.ExecuteScalar();
        return new Product(id, name, price);
    }
}