using Microsoft.Data.Sqlite;

namespace BusTicket.Infrastructure.Persistence;

public static class SqliteConnectionStrings
{
    /// <summary>
    /// Makes a relative <c>Data Source</c> relative to the application's content root instead of
    /// the process working directory, so the database lands in the same place however the app is started.
    /// </summary>
    public static string Resolve(string? connectionString, string contentRootPath)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("Connection string 'ConnectionStrings:Default' is not configured.");
        }

        var builder = new SqliteConnectionStringBuilder(connectionString);
        var isInMemory = builder.Mode == SqliteOpenMode.Memory
            || string.Equals(builder.DataSource, ":memory:", StringComparison.OrdinalIgnoreCase);

        if (!isInMemory && !string.IsNullOrEmpty(builder.DataSource) && !Path.IsPathRooted(builder.DataSource))
        {
            builder.DataSource = Path.GetFullPath(Path.Combine(contentRootPath, builder.DataSource));
        }

        return builder.ToString();
    }
}
