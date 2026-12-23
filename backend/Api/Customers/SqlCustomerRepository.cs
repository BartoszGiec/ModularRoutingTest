using Microsoft.Data.SqlClient;

namespace Api.Customers;

public class SqlCustomerRepository(string connectionString) : ICustomerRepository
{
    public IReadOnlyList<Customer> GetAll()
    {
        using var connection = new SqlConnection(connectionString);
        using var command = new SqlCommand("SELECT Id, Name, Email FROM Customers ORDER BY Id", connection);
        connection.Open();
        using var reader = command.ExecuteReader();

        var customers = new List<Customer>();
        while (reader.Read())
        {
            customers.Add(new Customer(reader.GetInt32(0), reader.GetString(1), reader.GetString(2)));
        }

        return customers;
    }

    public Customer? GetById(int id)
    {
        using var connection = new SqlConnection(connectionString);
        using var command = new SqlCommand("SELECT Id, Name, Email FROM Customers WHERE Id = @id", connection);
        command.Parameters.AddWithValue("@id", id);
        connection.Open();
        using var reader = command.ExecuteReader();

        return reader.Read()
            ? new Customer(reader.GetInt32(0), reader.GetString(1), reader.GetString(2))
            : null;
    }

    public Customer Add(string name, string email)
    {
        using var connection = new SqlConnection(connectionString);
        using var command = new SqlCommand(
            "INSERT INTO Customers (Name, Email) OUTPUT INSERTED.Id VALUES (@name, @email);",
            connection);
        command.Parameters.AddWithValue("@name", name);
        command.Parameters.AddWithValue("@email", email);
        connection.Open();

        var id = (int)command.ExecuteScalar();
        return new Customer(id, name, email);
    }
}