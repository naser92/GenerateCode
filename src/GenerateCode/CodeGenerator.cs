using System.Text;

internal sealed class CodeGenerator(string rootNamespace)
{
    public void Write(DatabaseSchema schema, string outputDirectory)
    {
        var entities = Path.Combine(outputDirectory, "Entities");
        var mappers = Path.Combine(outputDirectory, "Mappers");
        Directory.CreateDirectory(entities);
        Directory.CreateDirectory(mappers);
        foreach (var table in schema.Tables)
        {
            File.WriteAllText(Path.Combine(entities, $"{ToPascal(table.Name)}.cs"), Entity(table, schema));
            File.WriteAllText(Path.Combine(mappers, $"{ToPascal(table.Name)}Map.cs"), Mapper(table));
        }
    }

    private string Entity(TableSchema table, DatabaseSchema schema)
    {
        var name = ToPascal(table.Name);
        var sb = new StringBuilder($"namespace {rootNamespace}.Entities;\n\npublic sealed class {name}\n{{\n");
        foreach (var column in table.Columns)
            sb.AppendLine($"    public {ClrType(column)} {ToPascal(column.Name)} {{ get; set; }}");

        foreach (var fk in table.ForeignKeys)
            sb.AppendLine($"    public {ToPascal(fk.PrincipalTable.Name)}? {ToPascal(fk.PrincipalTable.Name)} {{ get; set; }}");

        foreach (var incoming in schema.Tables.SelectMany(t => t.ForeignKeys.Select(f => new { Table = t, ForeignKey = f })).Where(x => string.Equals(x.ForeignKey.PrincipalTable.Name, table.Name, StringComparison.OrdinalIgnoreCase) && (x.ForeignKey.PrincipalTable.Schema is null || string.Equals(x.ForeignKey.PrincipalTable.Schema, table.Schema, StringComparison.OrdinalIgnoreCase))))
            sb.AppendLine($"    public ICollection<{ToPascal(incoming.Table.Name)}> {ToPascal(incoming.Table.Name)}Items {{ get; set; }} = []; ");

        sb.AppendLine("}");
        return sb.ToString();
    }

    private string Mapper(TableSchema table)
    {
        var entity = ToPascal(table.Name);
        var sb = new StringBuilder($"using Microsoft.EntityFrameworkCore;\nusing Microsoft.EntityFrameworkCore.Metadata.Builders;\nusing {rootNamespace}.Entities;\n\nnamespace {rootNamespace}.Mappers;\n\npublic sealed class {entity}Map : IEntityTypeConfiguration<{entity}>\n{{\n    public void Configure(EntityTypeBuilder<{entity}> builder)\n    {{\n");
        sb.AppendLine(table.Schema is null or "" ? $"        builder.ToTable(\"{table.Name}\");" : $"        builder.ToTable(\"{table.Name}\", \"{table.Schema}\");");
        if (table.PrimaryKey.Count > 0) sb.AppendLine($"        builder.HasKey(x => new {{ {JoinProps(table.PrimaryKey)} }});");
        foreach (var c in table.Columns)
        {
            sb.AppendLine($"        builder.Property(x => x.{ToPascal(c.Name)})");
            sb.AppendLine($"            .HasColumnName(\"{c.Name}\")");
            sb.AppendLine($"            .HasColumnType(\"{c.StoreType}\"){(c.IsNullable ? ";" : ".IsRequired();")}");
            if (c.MaxLength is > 0) sb.AppendLine($"        builder.Property(x => x.{ToPascal(c.Name)}).HasMaxLength({c.MaxLength});");
            if (c.IsIdentity) sb.AppendLine($"        builder.Property(x => x.{ToPascal(c.Name)}).ValueGeneratedOnAdd();");
        }
        foreach (var i in table.Indexes.Where(i => i.Columns.All(c => !string.IsNullOrWhiteSpace(c))))
            sb.AppendLine($"        builder.HasIndex(x => new {{ {JoinProps(i.Columns)} }}).HasDatabaseName(\"{i.Name}\"){(i.IsUnique ? ".IsUnique();" : ";")}");
        foreach (var fk in table.ForeignKeys)
            sb.AppendLine($"        builder.HasOne(x => x.{ToPascal(fk.PrincipalTable.Name)}).WithMany(x => x.{entity}Items).HasForeignKey(x => new {{ {JoinProps(fk.Columns)} }}).HasConstraintName(\"{fk.Name}\");");
        sb.AppendLine("    }\n}");
        return sb.ToString();
    }

    private static string JoinProps(IEnumerable<string> columns) => string.Join(", ", columns.Select(c => $"x.{ToPascal(c)}"));

    private static string ClrType(ColumnSchema column)
    {
        var type = column.StoreType.ToLowerInvariant() switch
        {
            var t when t.Contains("bigint") => "long",
            var t when t.Contains("int") => "int",
            var t when t.Contains("decimal") || t.Contains("numeric") || t.Contains("money") => "decimal",
            var t when t.Contains("float") || t.Contains("double") => "double",
            var t when t.Contains("real") => "float",
            var t when t.Contains("bool") || t.Contains("bit") => "bool",
            var t when t.Contains("date") || t.Contains("time") => "DateTime",
            var t when t.Contains("uuid") || t.Contains("uniqueidentifier") => "Guid",
            var t when t.Contains("binary") || t.Contains("blob") || t.Contains("bytea") => "byte[]",
            _ => "string"
        };
        return column.IsNullable && type is not ("string" or "byte[]") ? type + "?" : type;
    }

    private static string ToPascal(string value) => string.Concat(value.Split(['_', '-', ' '], StringSplitOptions.RemoveEmptyEntries).Select(p => char.ToUpperInvariant(p[0]) + p[1..]));
}
