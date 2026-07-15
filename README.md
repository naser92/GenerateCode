# GenerateCode

GenerateCode is a C#/.NET console tool that reads a relational database schema and generates C# entity classes plus Entity Framework Core mapper classes (`IEntityTypeConfiguration<T>`). You can generate one table or every table in a database, including columns, primary keys, indexes, and relationships discovered from foreign keys.

## Supported providers

- SQL Server (`sqlserver`)
- PostgreSQL (`postgres`)
- MySQL/MariaDB (`mysql`)
- SQLite (`sqlite`)

## Usage

```bash
dotnet run --project src/GenerateCode -- \
  --provider sqlserver \
  --connection "Server=.;Database=Sales;Trusted_Connection=True;TrustServerCertificate=True" \
  --output ./generated \
  --namespace MyCompany.Sales \
  --tables dbo.Customers,dbo.Orders
```

Generate all tables by omitting `--tables` or by passing `--all`:

```bash
dotnet run --project src/GenerateCode -- \
  --provider postgres \
  --connection "Host=localhost;Database=sales;Username=postgres;Password=postgres" \
  --output ./generated \
  --namespace MyCompany.Sales \
  --all
```

## Options

| Option | Required | Description |
| --- | --- | --- |
| `--provider` | Yes | Database provider: `sqlserver`, `postgres`, `mysql`, or `sqlite`. |
| `--connection` | Yes | Provider connection string. |
| `--output` | Yes | Directory where `Entities/` and `Mappers/` are written. |
| `--namespace` | No | Root namespace for generated code. Defaults to `GeneratedCode`. |
| `--tables` | No | Comma-separated table list. Use `schema.table` when the database supports schemas. |
| `--all` | No | Generate all user tables. This is the default when `--tables` is not supplied. |

## Generated output

- `Entities/<EntityName>.cs`: POCO entity with scalar properties and navigation collections/references.
- `Mappers/<EntityName>Map.cs`: EF Core configuration class with table mapping, key mapping, column mapping, indexes, and foreign-key relationships.

> The generated mapper classes reference EF Core types, so add `Microsoft.EntityFrameworkCore` to the project that consumes the generated files.
