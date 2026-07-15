using System.Data.Common;
using System.Text;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using MySqlConnectorFactory = MySqlConnector.MySqlConnectorFactory;
using Npgsql;

var options = CliOptions.Parse(args);
if (!options.IsValid(out var error))
{
    Console.Error.WriteLine(error);
    Console.Error.WriteLine(CliOptions.Usage);
    return 1;
}

var provider = DatabaseProvider.Create(options.Provider, options.ConnectionString);
await using var connection = provider.CreateConnection();
await connection.OpenAsync();

var reader = new SchemaReader(connection, provider.Dialect);
var requestedTables = options.Tables.Count == 0 || options.AllTables ? null : options.Tables;
var schema = await reader.ReadAsync(requestedTables);

if (schema.Tables.Count == 0)
{
    Console.Error.WriteLine("No tables were found for the supplied selection.");
    return 2;
}

var generator = new CodeGenerator(options.Namespace);
generator.Write(schema, options.OutputDirectory);
Console.WriteLine($"Generated {schema.Tables.Count} entities and mapper classes in '{options.OutputDirectory}'.");
return 0;

internal sealed record CliOptions(
    string Provider,
    string ConnectionString,
    string OutputDirectory,
    string Namespace,
    IReadOnlyList<TableRef> Tables,
    bool AllTables)
{
    public const string Usage = "Usage: GenerateCode --provider <sqlserver|postgres|mysql|sqlite> --connection <connection-string> --output <directory> [--namespace <namespace>] [--tables schema.table,table] [--all]";

    public static CliOptions Parse(string[] args)
    {
        var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (!arg.StartsWith("--", StringComparison.Ordinal)) continue;
            var key = arg[2..];
            if (string.Equals(key, "all", StringComparison.OrdinalIgnoreCase))
            {
                values[key] = "true";
                continue;
            }
            values[key] = i + 1 < args.Length ? args[++i] : null;
        }

        var tables = values.TryGetValue("tables", out var tableText) && !string.IsNullOrWhiteSpace(tableText)
            ? tableText.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(TableRef.Parse).ToArray()
            : Array.Empty<TableRef>();

        return new CliOptions(
            values.GetValueOrDefault("provider") ?? string.Empty,
            values.GetValueOrDefault("connection") ?? string.Empty,
            values.GetValueOrDefault("output") ?? string.Empty,
            values.GetValueOrDefault("namespace") ?? "GeneratedCode",
            tables,
            values.ContainsKey("all"));
    }

    public bool IsValid(out string error)
    {
        if (string.IsNullOrWhiteSpace(Provider)) { error = "Missing --provider."; return false; }
        if (string.IsNullOrWhiteSpace(ConnectionString)) { error = "Missing --connection."; return false; }
        if (string.IsNullOrWhiteSpace(OutputDirectory)) { error = "Missing --output."; return false; }
        if (AllTables && Tables.Count > 0) { error = "Use either --all or --tables, not both."; return false; }
        error = string.Empty;
        return true;
    }
}

internal sealed record TableRef(string? Schema, string Name)
{
    public static TableRef Parse(string value)
    {
        var parts = value.Split('.', 2, StringSplitOptions.TrimEntries);
        return parts.Length == 2 ? new TableRef(parts[0], parts[1]) : new TableRef(null, parts[0]);
    }
}

internal sealed record DatabaseProvider(string Name, string ConnectionString, ISchemaDialect Dialect, DbProviderFactory Factory)
{
    public DbConnection CreateConnection()
    {
        var connection = Factory.CreateConnection() ?? throw new InvalidOperationException($"Unable to create {Name} connection.");
        connection.ConnectionString = ConnectionString;
        return connection;
    }

    public static DatabaseProvider Create(string provider, string connectionString) => provider.ToLowerInvariant() switch
    {
        "sqlserver" or "mssql" => new("sqlserver", connectionString, new SqlServerDialect(), SqlClientFactory.Instance),
        "postgres" or "postgresql" => new("postgres", connectionString, new PostgresDialect(), NpgsqlFactory.Instance),
        "mysql" or "mariadb" => new("mysql", connectionString, new MySqlDialect(), MySqlConnectorFactory.Instance),
        "sqlite" => new("sqlite", connectionString, new SqliteDialect(), SqliteFactory.Instance),
        _ => throw new ArgumentException($"Unsupported provider '{provider}'.")
    };
}
