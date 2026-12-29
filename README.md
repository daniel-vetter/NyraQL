# NyraQL

A KQL-like query language for .NET applications. Users write scripts with pipes; the engine
translates as much as possible to SQL and runs the rest in memory, with identical semantics.

```
transactions
| where bookedAt >= ago(30d) and purpose !contains "miete"
| summarize total = sum(value: amount) by month = startofmonth(bookedAt)
| sort by month
```

## Features

- **Language modeled on KQL**: `where`, `project`, `extend`, `summarize`, `join`, `union`,
  `let`, subqueries with `in`, null-safe comparisons and more.
- **SQL where possible, memory where necessary**: a splitter decides per query which part runs in the
  database. Postgres and SQLite are supported.
- **Multi-tenant**: tables are SQL queries with context values such as `{tenant}` that are bound only at
  execution time.
- **Custom functions**: with a C# implementation, optional SQL translation, and tables and custom
  result types as arguments. This lets you build dashboards from building blocks such as `kpi(...)`.
- **Editor support**: error markers, completion, hover, signature help, highlighting and
  formatting, independent of the database.
- **No dependencies**: the library works against `DbConnection`. The application brings the
  driver.

## Example

```csharp
var engine = QueryEngine.Create(SqlDialect.Detect(connection))
    .AddTable("transactions", t => t
        .Sql("SELECT * FROM buchungen WHERE mandant = {tenant}")
        .Column("amount", DataType.Decimal, sqlName: "betrag")
        .Column("purpose", DataType.String, sqlName: "zweck")
        .Column("bookedAt", DataType.DateTime, sqlName: "gebucht_am"))
    .AddFunction("net", f => f
        .Description("Amount without 19 % VAT.")
        .Parameter("value", DataType.Decimal)
        .Returns(DataType.Decimal)
        .Implementation(i => i.Get<decimal?>("value") / 1.19m)
        .Sql("({value} / 1.19)"))
    .Build();

var result = await engine.RunAsync(code, connection, context: new Dictionary<string, object?> { ["tenant"] = tenantId });
if (result.IsSuccess)
    Render(result.Value);
else
    ShowErrors(result.Diagnostics, result.Error);
```

The engine is immutable after `Build()` and can be shared as a singleton. A complete,
runnable example is in [DVetter.NyraQL.Sample](https://github.com/daniel-vetter/NyraQL/blob/main/DVetter.NyraQL.Sample/Program.cs).

## Documentation

- [Language reference](https://github.com/daniel-vetter/NyraQL/blob/main/docs/Language.md): syntax, operators, functions and differences from KQL
- [Integration](https://github.com/daniel-vetter/NyraQL/blob/main/docs/Integration.md): engine, tables, functions and running scripts from C#

## Projects

| Project | Contents |
|---|---|
| `DVetter.NyraQL` | the library |
| `DVetter.NyraQL.Tests` | tests, including comparisons of SQL and in-memory execution against Postgres and SQLite |
| `DVetter.NyraQL.Playground` | Blazor app with Monaco editor, shows plan, SQL and result. Runs the queries against SQLite in memory and against a Postgres container it starts itself with `wslc`, `docker` or `podman` |
| `DVetter.NyraQL.Sample` | small console app |

## Tests

```
dotnet test DVetter.NyraQL.Tests
```

The Postgres comparisons run when `NYRAQL_POSTGRES` contains a connection string:

```
docker run -d --rm -p 55432:5432 -e POSTGRES_PASSWORD=nyraql -e POSTGRES_USER=nyraql -e POSTGRES_DB=nyraql postgres:18
NYRAQL_POSTGRES="Host=127.0.0.1;Port=55432;Username=nyraql;Password=nyraql;Database=nyraql" dotnet test DVetter.NyraQL.Tests
```

## Status

Preview release. The API may still change before version 1.0.
