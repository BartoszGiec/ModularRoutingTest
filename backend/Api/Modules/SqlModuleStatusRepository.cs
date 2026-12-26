using Microsoft.Data.SqlClient;

namespace Api.Modules;

public class SqlModuleStatusRepository(string connectionString) : IModuleStatusRepository
{
    public IReadOnlyList<ModuleStatus> GetAll()
    {
        using var connection = new SqlConnection(connectionString);
        using var command = new SqlCommand("SELECT Name, IsEnabled FROM Modules ORDER BY Name", connection);
        connection.Open();
        using var reader = command.ExecuteReader();

        var modules = new List<ModuleStatus>();
        while (reader.Read())
        {
            modules.Add(new ModuleStatus(reader.GetString(0), reader.GetBoolean(1)));
        }

        return modules;
    }

    public bool IsEnabled(string id)
    {
        using var connection = new SqlConnection(connectionString);
        using var command = new SqlCommand("SELECT IsEnabled FROM Modules WHERE Name = @name", connection);
        command.Parameters.AddWithValue("@name", id);
        connection.Open();

        // Fail-closed: a module without a row in the Modules table is disabled.
        var result = command.ExecuteScalar();
        return result is true;
    }

    public bool SetEnabled(string id, bool isEnabled)
    {
        using var connection = new SqlConnection(connectionString);
        using var command = new SqlCommand(
            "UPDATE Modules SET IsEnabled = @isEnabled WHERE Name = @name",
            connection);
        command.Parameters.AddWithValue("@isEnabled", isEnabled);
        command.Parameters.AddWithValue("@name", id);
        connection.Open();
        return command.ExecuteNonQuery() > 0;
    }
}