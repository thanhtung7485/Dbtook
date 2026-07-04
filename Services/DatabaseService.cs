using Microsoft.Data.SqlClient;
using SqlTableCleaner.Models;

namespace SqlTableCleaner.Services;

public sealed class DatabaseService
{
    public string BuildConnectionString(ConnectionSettings settings)
    {
        var builder = new SqlConnectionStringBuilder
        {
            DataSource = settings.Server,
            InitialCatalog = settings.Database,
            TrustServerCertificate = settings.TrustServerCertificate,
            Encrypt = settings.Encrypt,
            ConnectTimeout = settings.ConnectionTimeout > 0 ? settings.ConnectionTimeout : 15
        };

        if (string.IsNullOrWhiteSpace(settings.User))
        {
            builder.IntegratedSecurity = true;
        }
        else
        {
            builder.UserID = settings.User;
            builder.Password = settings.Password;
        }

        return builder.ConnectionString;
    }

    public async Task TestConnectionAsync(ConnectionSettings settings)
    {
        await using var connection = new SqlConnection(BuildConnectionString(settings));
        await connection.OpenAsync();
    }

    public async Task<List<TableInfo>> GetTablesAsync(ConnectionSettings settings, IReadOnlyCollection<string> blockedTables)
    {
        var blockedSet = BuildBlockedTableSet(blockedTables);
        var tables = new List<TableInfo>();

        const string sql = """
            SELECT
                s.name AS SchemaName,
                t.name AS TableName,
                COALESCE(SUM(CASE WHEN p.index_id IN (0, 1) THEN p.rows ELSE 0 END), 0) AS RowCount
            FROM sys.tables t
            INNER JOIN sys.schemas s ON s.schema_id = t.schema_id
            LEFT JOIN sys.partitions p ON p.object_id = t.object_id
            WHERE t.is_ms_shipped = 0
            GROUP BY s.name, t.name
            ORDER BY s.name, t.name;
            """;

        await using var connection = new SqlConnection(BuildConnectionString(settings));
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var schema = reader.GetString(0);
            var table = reader.GetString(1);
            var fullName = $"{schema}.{table}";
            var isBlocked = blockedSet.Contains(table) || blockedSet.Contains(fullName);

            tables.Add(new TableInfo
            {
                SchemaName = schema,
                TableName = table,
                RowCount = reader.GetInt64(2),
                IsBlocked = isBlocked,
                Status = isBlocked ? "Blocked by appsettings" : string.Empty
            });
        }

        return tables;
    }

    public async Task<long> GetRowCountAsync(ConnectionSettings settings, TableInfo table)
    {
        await using var connection = new SqlConnection(BuildConnectionString(settings));
        await connection.OpenAsync();
        await using var command = new SqlCommand($"SELECT COUNT_BIG(*) FROM {table.QuotedName};", connection);
        var result = await command.ExecuteScalarAsync();
        return Convert.ToInt64(result);
    }

    public async Task<List<ForeignKeyRelation>> GetForeignKeysAsync(ConnectionSettings settings)
    {
        var relations = new List<ForeignKeyRelation>();
        const string sql = """
            SELECT
                child_schema.name + '.' + child_table.name AS ChildFullName,
                parent_schema.name + '.' + parent_table.name AS ParentFullName
            FROM sys.foreign_keys fk
            INNER JOIN sys.tables child_table ON child_table.object_id = fk.parent_object_id
            INNER JOIN sys.schemas child_schema ON child_schema.schema_id = child_table.schema_id
            INNER JOIN sys.tables parent_table ON parent_table.object_id = fk.referenced_object_id
            INNER JOIN sys.schemas parent_schema ON parent_schema.schema_id = parent_table.schema_id
            WHERE child_table.is_ms_shipped = 0
              AND parent_table.is_ms_shipped = 0;
            """;

        await using var connection = new SqlConnection(BuildConnectionString(settings));
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            relations.Add(new ForeignKeyRelation
            {
                ChildFullName = reader.GetString(0),
                ParentFullName = reader.GetString(1)
            });
        }

        return relations;
    }

    public async Task<int> ClearTableAsync(ConnectionSettings settings, TableInfo table, ClearActionType actionType)
    {
        var statement = actionType == ClearActionType.Delete
            ? $"DELETE FROM {table.QuotedName};"
            : $"TRUNCATE TABLE {table.QuotedName};";

        await using var connection = new SqlConnection(BuildConnectionString(settings));
        await connection.OpenAsync();
        await using var command = new SqlCommand(statement, connection) { CommandTimeout = 0 };
        return await command.ExecuteNonQueryAsync();
    }

    private static HashSet<string> BuildBlockedTableSet(IEnumerable<string> blockedTables)
        => blockedTables
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value.Trim())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
}
