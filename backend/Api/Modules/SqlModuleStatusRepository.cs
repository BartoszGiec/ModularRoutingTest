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

    public void InsertMissing(IReadOnlyList<string> ids)
    {
        using var connection = new SqlConnection(connectionString);
        connection.Open();
        foreach (var id in ids)
        {
            using var command = new SqlCommand(
                // Decision 13/14: insert-if-missing, disabled by default. The NOT EXISTS guard
                // leaves existing rows untouched, so a stored IsEnabled is never reset.
                "IF NOT EXISTS (SELECT 1 FROM Modules WHERE Name = @name) " +
                "INSERT INTO Modules (Name, IsEnabled) VALUES (@name, 0)",
                connection);
            command.Parameters.AddWithValue("@name", id);
            command.ExecuteNonQuery();
        }
    }
}