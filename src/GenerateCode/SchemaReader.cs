using System.Data.Common;

internal interface ISchemaDialect
{
    string TablesSql { get; }
    string ColumnsSql { get; }
    string PrimaryKeysSql { get; }
    string ForeignKeysSql { get; }
    string IndexesSql { get; }
    string DefaultSchema { get; }
}

internal sealed class SchemaReader(DbConnection connection, ISchemaDialect dialect)
{
    public async Task<DatabaseSchema> ReadAsync(IReadOnlyList<TableRef>? requestedTables)
    {
        var tables = await ReadTablesAsync();
        if (requestedTables is { Count: > 0 })
        {
            tables = tables.Where(t => requestedTables.Any(r => Matches(t, r))).ToList();
        }

        await ReadColumnsAsync(tables);
        await ReadPrimaryKeysAsync(tables);
        await ReadForeignKeysAsync(tables);
        await ReadIndexesAsync(tables);
        return new DatabaseSchema(tables);
    }

    private static bool Matches(TableSchema table, TableRef requested) =>
        string.Equals(table.Name, requested.Name, StringComparison.OrdinalIgnoreCase) &&
        (requested.Schema is null || string.Equals(table.Schema, requested.Schema, StringComparison.OrdinalIgnoreCase));

    private async Task<List<TableSchema>> ReadTablesAsync()
    {
        var rows = await QueryAsync(dialect.TablesSql);
        return rows.Select(r => new TableSchema(ReadString(r, "schema"), ReadString(r, "name")!)).ToList();
    }

    private async Task ReadColumnsAsync(List<TableSchema> tables)
    {
        foreach (var row in await QueryAsync(dialect.ColumnsSql))
        {
            var table = Find(tables, row);
            table?.Columns.Add(new ColumnSchema(
                ReadString(row, "name")!, ReadString(row, "store_type")!, ReadBool(row, "is_nullable"),
                ReadInt(row, "max_length"), ReadInt(row, "precision"), ReadInt(row, "scale"), ReadBool(row, "is_identity")));
        }
    }

    private async Task ReadPrimaryKeysAsync(List<TableSchema> tables)
    {
        foreach (var row in await QueryAsync(dialect.PrimaryKeysSql))
        {
            Find(tables, row)?.PrimaryKey.Add(ReadString(row, "column_name")!);
        }
    }

    private async Task ReadForeignKeysAsync(List<TableSchema> tables)
    {
        foreach (var group in (await QueryAsync(dialect.ForeignKeysSql)).GroupBy(r => new { TableSchema = ReadString(r, "schema"), Table = ReadString(r, "table_name"), Name = ReadString(r, "fk_name") }))
        {
            var table = tables.SingleOrDefault(t => string.Equals(t.Schema, group.Key.TableSchema, StringComparison.OrdinalIgnoreCase) && string.Equals(t.Name, group.Key.Table, StringComparison.OrdinalIgnoreCase));
            if (table is null) continue;
            var ordered = group.OrderBy(r => ReadInt(r, "ordinal") ?? 0).ToArray();
            table.ForeignKeys.Add(new ForeignKeySchema(
                group.Key.Name!, ordered.Select(r => ReadString(r, "column_name")!).ToArray(),
                new TableRef(ReadString(ordered[0], "principal_schema"), ReadString(ordered[0], "principal_table")!),
                ordered.Select(r => ReadString(r, "principal_column")!).ToArray()));
        }
    }

    private async Task ReadIndexesAsync(List<TableSchema> tables)
    {
        foreach (var group in (await QueryAsync(dialect.IndexesSql)).GroupBy(r => new { TableSchema = ReadString(r, "schema"), Table = ReadString(r, "table_name"), Name = ReadString(r, "index_name"), Unique = ReadBool(r, "is_unique") }))
        {
            var table = tables.SingleOrDefault(t => string.Equals(t.Schema, group.Key.TableSchema, StringComparison.OrdinalIgnoreCase) && string.Equals(t.Name, group.Key.Table, StringComparison.OrdinalIgnoreCase));
            if (table is null || table.PrimaryKey.SequenceEqual(group.Select(r => ReadString(r, "column_name")!))) continue;
            table.Indexes.Add(new IndexSchema(group.Key.Name!, group.OrderBy(r => ReadInt(r, "ordinal") ?? 0).Select(r => ReadString(r, "column_name")!).ToArray(), group.Key.Unique));
        }
    }

    private TableSchema? Find(List<TableSchema> tables, Dictionary<string, object?> row) => tables.SingleOrDefault(t => string.Equals(t.Schema ?? dialect.DefaultSchema, ReadString(row, "schema") ?? dialect.DefaultSchema, StringComparison.OrdinalIgnoreCase) && string.Equals(t.Name, ReadString(row, "table_name"), StringComparison.OrdinalIgnoreCase));

    private async Task<List<Dictionary<string, object?>>> QueryAsync(string sql)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<Dictionary<string, object?>>();
        while (await reader.ReadAsync())
        {
            var row = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < reader.FieldCount; i++) row[reader.GetName(i)] = await reader.IsDBNullAsync(i) ? null : reader.GetValue(i);
            rows.Add(row);
        }
        return rows;
    }

    private static string? ReadString(Dictionary<string, object?> row, string key) => row.TryGetValue(key, out var value) ? Convert.ToString(value) : null;
    private static int? ReadInt(Dictionary<string, object?> row, string key) => row.TryGetValue(key, out var value) && value is not null ? Convert.ToInt32(value) : null;
    private static bool ReadBool(Dictionary<string, object?> row, string key) => row.TryGetValue(key, out var value) && value is not null && Convert.ToBoolean(value);
}
