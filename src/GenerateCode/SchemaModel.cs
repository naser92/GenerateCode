internal sealed record DatabaseSchema(IReadOnlyList<TableSchema> Tables)
{
    public TableSchema Find(TableRef table) => Tables.Single(t =>
        string.Equals(t.Name, table.Name, StringComparison.OrdinalIgnoreCase) &&
        (table.Schema is null || string.Equals(t.Schema, table.Schema, StringComparison.OrdinalIgnoreCase)));
}

internal sealed record TableSchema(string? Schema, string Name)
{
    public List<ColumnSchema> Columns { get; } = [];
    public List<string> PrimaryKey { get; } = [];
    public List<ForeignKeySchema> ForeignKeys { get; } = [];
    public List<IndexSchema> Indexes { get; } = [];
    public string FullName => string.IsNullOrWhiteSpace(Schema) ? Name : $"{Schema}.{Name}";
}

internal sealed record ColumnSchema(string Name, string StoreType, bool IsNullable, int? MaxLength, int? Precision, int? Scale, bool IsIdentity);
internal sealed record ForeignKeySchema(string Name, IReadOnlyList<string> Columns, TableRef PrincipalTable, IReadOnlyList<string> PrincipalColumns);
internal sealed record IndexSchema(string Name, IReadOnlyList<string> Columns, bool IsUnique);
