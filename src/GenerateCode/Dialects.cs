internal sealed class SqlServerDialect : ISchemaDialect
{
    public string DefaultSchema => "dbo";
    public string TablesSql => "select s.name [schema], t.name [name] from sys.tables t join sys.schemas s on s.schema_id=t.schema_id where t.is_ms_shipped=0 order by s.name,t.name";
    public string ColumnsSql => "select s.name [schema], t.name table_name, c.name [name], ty.name store_type, c.is_nullable, nullif(c.max_length,-1) max_length, c.precision, c.scale, c.is_identity from sys.columns c join sys.tables t on t.object_id=c.object_id join sys.schemas s on s.schema_id=t.schema_id join sys.types ty on ty.user_type_id=c.user_type_id order by s.name,t.name,c.column_id";
    public string PrimaryKeysSql => "select s.name [schema], t.name table_name, c.name column_name from sys.key_constraints kc join sys.index_columns ic on ic.object_id=kc.parent_object_id and ic.index_id=kc.unique_index_id join sys.columns c on c.object_id=ic.object_id and c.column_id=ic.column_id join sys.tables t on t.object_id=kc.parent_object_id join sys.schemas s on s.schema_id=t.schema_id where kc.type='PK' order by s.name,t.name,ic.key_ordinal";
    public string ForeignKeysSql => "select s.name [schema], t.name table_name, fk.name fk_name, pc.name column_name, rs.name principal_schema, rt.name principal_table, rc.name principal_column, fkc.constraint_column_id ordinal from sys.foreign_keys fk join sys.foreign_key_columns fkc on fkc.constraint_object_id=fk.object_id join sys.tables t on t.object_id=fk.parent_object_id join sys.schemas s on s.schema_id=t.schema_id join sys.columns pc on pc.object_id=t.object_id and pc.column_id=fkc.parent_column_id join sys.tables rt on rt.object_id=fk.referenced_object_id join sys.schemas rs on rs.schema_id=rt.schema_id join sys.columns rc on rc.object_id=rt.object_id and rc.column_id=fkc.referenced_column_id order by s.name,t.name,fk.name,fkc.constraint_column_id";
    public string IndexesSql => "select s.name [schema], t.name table_name, i.name index_name, c.name column_name, i.is_unique, ic.key_ordinal ordinal from sys.indexes i join sys.index_columns ic on ic.object_id=i.object_id and ic.index_id=i.index_id join sys.columns c on c.object_id=i.object_id and c.column_id=ic.column_id join sys.tables t on t.object_id=i.object_id join sys.schemas s on s.schema_id=t.schema_id where i.is_primary_key=0 and i.name is not null order by s.name,t.name,i.name,ic.key_ordinal";
}

internal sealed class PostgresDialect : ISchemaDialect
{
    public string DefaultSchema => "public";
    public string TablesSql => "select table_schema as schema, table_name as name from information_schema.tables where table_type='BASE TABLE' and table_schema not in ('pg_catalog','information_schema') order by table_schema, table_name";
    public string ColumnsSql => "select table_schema as schema, table_name, column_name as name, data_type as store_type, (is_nullable='YES') as is_nullable, character_maximum_length as max_length, numeric_precision as precision, numeric_scale as scale, (column_default like 'nextval%') as is_identity from information_schema.columns order by table_schema, table_name, ordinal_position";
    public string PrimaryKeysSql => "select tc.table_schema as schema, tc.table_name, kcu.column_name from information_schema.table_constraints tc join information_schema.key_column_usage kcu on kcu.constraint_schema=tc.constraint_schema and kcu.constraint_name=tc.constraint_name where tc.constraint_type='PRIMARY KEY' order by tc.table_schema,tc.table_name,kcu.ordinal_position";
    public string ForeignKeysSql => "select tc.table_schema as schema, tc.table_name, tc.constraint_name fk_name, kcu.column_name, ccu.table_schema principal_schema, ccu.table_name principal_table, ccu.column_name principal_column, kcu.ordinal_position ordinal from information_schema.table_constraints tc join information_schema.key_column_usage kcu on kcu.constraint_schema=tc.constraint_schema and kcu.constraint_name=tc.constraint_name join information_schema.constraint_column_usage ccu on ccu.constraint_schema=tc.constraint_schema and ccu.constraint_name=tc.constraint_name where tc.constraint_type='FOREIGN KEY' order by tc.table_schema,tc.table_name,tc.constraint_name,kcu.ordinal_position";
    public string IndexesSql => "select schemaname as schema, tablename as table_name, indexname as index_name, '' as column_name, false as is_unique, 1 as ordinal from pg_indexes where schemaname not in ('pg_catalog','information_schema') and indexdef not like 'CREATE UNIQUE INDEX%' and indexdef not like 'CREATE INDEX%pkey%'";
}

internal sealed class MySqlDialect : ISchemaDialect
{
    public string DefaultSchema => string.Empty;
    public string TablesSql => "select table_schema as schema, table_name as name from information_schema.tables where table_type='BASE TABLE' and table_schema = database() order by table_name";
    public string ColumnsSql => "select table_schema as schema, table_name, column_name as name, data_type as store_type, is_nullable='YES' as is_nullable, character_maximum_length as max_length, numeric_precision as precision, numeric_scale as scale, extra like '%auto_increment%' as is_identity from information_schema.columns where table_schema = database() order by table_name, ordinal_position";
    public string PrimaryKeysSql => "select table_schema as schema, table_name, column_name from information_schema.key_column_usage where constraint_name='PRIMARY' and table_schema=database() order by table_name, ordinal_position";
    public string ForeignKeysSql => "select table_schema as schema, table_name, constraint_name fk_name, column_name, referenced_table_schema principal_schema, referenced_table_name principal_table, referenced_column_name principal_column, ordinal_position ordinal from information_schema.key_column_usage where referenced_table_name is not null and table_schema=database() order by table_name,constraint_name,ordinal_position";
    public string IndexesSql => "select table_schema as schema, table_name, index_name, column_name, non_unique=0 as is_unique, seq_in_index ordinal from information_schema.statistics where table_schema=database() and index_name <> 'PRIMARY' order by table_name,index_name,seq_in_index";
}

internal sealed class SqliteDialect : ISchemaDialect
{
    public string DefaultSchema => string.Empty;
    public string TablesSql => "select '' as schema, name from sqlite_master where type='table' and name not like 'sqlite_%' order by name";
    public string ColumnsSql => "select '' as schema, m.name table_name, p.name, p.type store_type, p.[notnull]=0 as is_nullable, null max_length, null precision, null scale, pk > 0 and lower(p.type)='integer' as is_identity from sqlite_master m join pragma_table_info(m.name) p where m.type='table' and m.name not like 'sqlite_%' order by m.name,p.cid";
    public string PrimaryKeysSql => "select '' as schema, m.name table_name, p.name column_name from sqlite_master m join pragma_table_info(m.name) p where m.type='table' and p.pk > 0 order by m.name,p.pk";
    public string ForeignKeysSql => "select '' as schema, m.name table_name, 'FK_' || m.name || '_' || f.[table] fk_name, f.[from] column_name, '' principal_schema, f.[table] principal_table, f.[to] principal_column, f.seq ordinal from sqlite_master m join pragma_foreign_key_list(m.name) f where m.type='table' order by m.name,f.id,f.seq";
    public string IndexesSql => "select '' as schema, m.name table_name, il.name index_name, ii.name column_name, il.[unique] is_unique, ii.seqno ordinal from sqlite_master m join pragma_index_list(m.name) il join pragma_index_info(il.name) ii where m.type='table' and il.origin <> 'pk' order by m.name,il.name,ii.seqno";
}
