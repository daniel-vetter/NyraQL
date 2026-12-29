# Integrating NyraQL

This page covers the C# side: how an application builds an engine, provides tables and functions,
and runs scripts. The language itself is described in [Language.md](Language.md).

## Building an engine

An engine is configured once at startup. `Build()` returns an immutable object that can be
safely shared across threads and requests, for example as a singleton:

```csharp
services.AddSingleton(QueryEngine.Create(SqlDialect.Postgres)
    .AddTable("transactions", t => t
        .Sql("SELECT * FROM buchungen WHERE mandant = {tenant}")
        .Column("amount", DataType.Decimal, sqlName: "betrag")
        .Column("purpose", DataType.String, sqlName: "zweck")
        .Column("bookedAt", DataType.DateTime, sqlName: "gebucht_am"))
    .AddTable("users", t => t
        .Sql("SELECT * FROM benutzer")
        .Column("name", DataType.String))
    .AddFunction("net", f => f
        .Description("Amount without 19 % VAT.")
        .Parameter("value", DataType.Decimal)
        .Returns(DataType.Decimal)
        .Implementation(i => i.Get<decimal?>("value") / 1.19m)
        .Sql("({value} / 1.19)"))
    .AddParameter("since", DataType.DateTime, "Start of the period")
    .WithLimits(new ExecutionLimits(MaxResultRows: 10_000, Timeout: TimeSpan.FromSeconds(30)))
    .Build());
```

`SqlDialect.Detect(connection)` detects the dialect from an Npgsql or SQLite connection.

The builder itself is not thread-safe. Populate it on one thread, then use only the engine.
Later changes to the builder do not affect an engine that has already been built.

## Tables

`AddTable(name, t => …)` adds a table. The first method chooses the kind of source, the columns
follow. Without a source you cannot reach `Column` at all, and after `Sql` the builder only offers
what fits SQL tables:

```csharp
.AddTable("transactions", t => t
    .Sql("SELECT * FROM buchungen WHERE mandant = {tenant}")
    .Column("amount", DataType.Decimal, sqlName: "betrag"))
.AddTable("users", t => t
    .Sql("SELECT * FROM benutzer")
    .Column("name", DataType.String))
.AddTable("labels", t => t
    .Load(ctx => LoadLabels(ctx.Values["tenant"]))
    .Column("label", DataType.String))
.AddTable("fixed", t => t.Data(tableData))
```

| Source | Meaning |
|---|---|
| `.Sql("SELECT … {tenant}")` | an SQL query, `{name}` is bound from the context at execution time |
| `.Load(ctx => …)` | loads the data on every execution, `ctx.Values` contains the context |
| `.Data(tableData)` | fixed data, the columns come from the data |

- An SQL table is always a query, never a database table directly. This way the application
  decides deliberately what users see: which rows (for example only their own tenant) and which columns. The
  storage model of the database stays separate from the model users work with. The query costs the
  database nothing; it is resolved during planning.
- `.Column(name, type, sqlName:, storage:, timeZone:)` adds an SQL column. Without `sqlName` its
  SQL name is the same as in the language. `storage` and `timeZone` define how datetimes are stored
  (UTC, with time zone or local time). In-memory tables only have a name and a type.
- Every table needs at least one column.
- A context value such as `{tenant}` must be supplied at execution time. If it is missing, execution aborts
  instead of running without the filter. Whether every table actually filters by tenant is up to the application.
- SQL and in-memory tables can be mixed in one query. Whatever involves only SQL tables runs in
  the database, the rest in memory.

The builders are a convenience. A ready-made source works just as well, for example when several engines
share the same table:

```csharp
.AddTable(new SqlTableSource
{
    Name = "users",
    Sql = "SELECT * FROM benutzer",
    Columns = [new SqlColumn { Name = "name", Type = DataType.String }],
})
.AddTable(new InMemoryTableSource { Name = "labels", Columns = [...], Load = ctx => … })
.AddTable(InMemoryTableSource.From("fixed", tableData))
```

### Filter and column hints

A `Load` function learns which part of the table the query needs. That matters when the data
comes from an expensive source such as an HTTP API: for `stuff | where ts >= ago(90d)` it does not
have to fetch the whole history.

```csharp
.AddTable("stuff", t => t
    .Load(ctx =>
    {
        var since = ctx.Filters
            .FirstOrDefault(f => f is { Column: "ts", Operator: FilterOperator.GreaterThanOrEqual })?.Value as DateTime?;
        return FetchStuff(since, ctx.Columns, ctx.CancellationToken);
    })
    .Column("ts", DataType.DateTime)
    .Column("value", DataType.Long))
```

- `ctx.Columns` lists the columns the query actually uses. The source may return exactly these or all declared columns, in any order.
- `ctx.Filters` lists the conditions of the `where` clauses that directly follow the table. The
  planner moves a `where` in front of an `extend` it does not depend on, so those count too. Each one is a `column operator value`
  with the operators `==`, `!=`, `<`, `<=`, `>`, `>=` and `in` (then `Values` holds the list). The column
  may be on either side; `100 < value` arrives as `value > 100`.
- The value is already evaluated: literals, parameters such as `@since` and built-in functions such as
  `ago(90d)` or `@since + 30d` become plain values.
- Only conditions joined with `and` count. `or`, negations, comparisons between two columns and
  conditions with your own functions are left out, because the engine cannot describe them as a
  simple restriction.
- The filters are hints. The engine applies every condition again after loading, so a source may
  ignore some or all of them, or filter more coarsely (for example by day instead of by second). It
  must never return fewer rows than the filters allow.

## Running scripts

```csharp
var result = await engine.RunAsync(code, connection,
    parameters: new Dictionary<string, object?> { ["since"] = DateTime.UtcNow.AddDays(-30) },
    context: new Dictionary<string, object?> { ["tenant"] = tenantId },
    transaction: currentTransaction);

if (!result.IsSuccess)
    ShowErrors(result.Diagnostics, result.Error);   // Diagnostics: Start, Length, Message
else
    Render(result.Value);                           // TableData, custom DTO or simple value
```

- `result.Value` is the value of the last expression in the script; tables are already fully loaded.
- Script errors, runtime errors such as division by 0, and exceeded limits are returned in the
  result. Programming errors remain exceptions, such as a missing connection when the query needs the
  database. Errors from the database itself are also thrown as exceptions.
- The engine opens a closed connection itself and closes it again afterwards. An active
  transaction is passed to every command.
- A `DbConnection` is not thread-safe. Concurrent executions need their own connections.

### Checking a script without running it

`Prepare` checks and plans a script without touching the database, for example when a user saves a
report. The prepared query can be run later, any number of times:

```csharp
var query = engine.Prepare(code);
if (!query.CanExecute)
    return ShowErrors(query.Diagnostics, query.Error);

var result = await engine.RunAsync(query, connection, context: new Dictionary<string, object?> { ["tenant"] = tenantId });
```

- `query.Diagnostics` lists the errors in the script, `query.Sql` holds the SQL that will be sent.
- `RunAsync(code, …)` is the same as `RunAsync(engine.Prepare(code), …)`.
- A prepared query belongs to the engine that created it.
- `query.ReturnType` tells what the script returns before it runs: a `TableType` with its columns, a
  scalar type, or a custom type such as `DataType.Opaque("Chart")`. The application can pick the
  right view with it, for example a grid with paging or a chart.

### Warnings about whole tables read into memory

A step that the database cannot run, such as a custom function, makes the rest of the query run in
memory. If nothing before that step narrows the rows in the database, the engine has to read the
whole table. `Prepare` reports this as a warning at the step that causes it:

```csharp
var query = engine.Prepare("transactions | where isSuspicious(purpose)");
foreach (var warning in query.Warnings)
    Console.WriteLine(warning.Message);
// 'isSuspicious' does not run in the database, so the query continues in memory and reads all rows
// of 'transactions'. Narrow them first with a 'where' or 'take' that the database can run.
```

- A query with warnings can still be executed. The application decides: show them, or refuse to save
  such a query.
- `QueryResult.Warnings` carries the same warnings with positions, and
  `engine.LanguageService.GetWarnings(code)` returns them for the editor.
- No warning is given if the database part contains a `where`, `take` or `summarize`, or if the
  in-memory part only adds or removes columns and so streams the rows through.
- The check does not know how large a table is and how much a `where` removes. Set
  `ExecutionLimits.MaxDatabaseRows` as well; it aborts a query that reads too many rows whatever the
  check concluded.
- A join that runs in memory reads both of its sides; a table joined to an in-memory source is
  reported even if it is small.

### Paging

Users write their scripts without thinking about pages; the application asks for the part it shows:

```csharp
var result = await engine.RunAsync(query, connection, page: new QueryPage(Offset: 40, Size: 20));

Show((TableData)result.Value!);          // at most 20 rows
nextButton.Enabled = result.HasMore;     // rows follow after this page
```

- The page is applied behind the last step of the script. If everything runs in the database it becomes
  `LIMIT`/`OFFSET` there; otherwise the engine stops reading as soon as the page is full.
- `HasMore` costs one extra row, not a second query. There is no total count; run `… | count` if you need one.
- A page only applies if the script returns a table. For a chart or a single value it is ignored and
  `HasMore` is `false`, because a function such as a chart needs its whole input.
- Without a `sort` in the script the database does not guarantee an order, so pages may overlap or skip
  rows. Require a `sort` if that matters.
- The page size must not exceed `MaxResultRows`. That limit keeps guarding runs without a page.
- `engine.Prepare(code, page)` plans the page into the query, so `query.Plan` and `query.Sql` show it;
  `RunAsync(query, …)` then loads that page.
- A high offset is cheap in the database but not behind an in-memory step such as a custom function:
  the rows before the page are then read and dropped, and `MaxDatabaseRows` applies to them.

For the editor, `engine.LanguageService` provides error markers, completion, hover,
signature help and highlighting. It does not need a database for this.

## Functions

`AddFunction(name, f => …)` describes a function:

| Method | Meaning |
|---|---|
| `.Description(text)` | text for hover and completion |
| `.Parameter(name, type, isRequired:, description:)` | a parameter, `type` can also be `DataType.AnyTable` or a result type |
| `.Returns(type)` / `.Returns(c => …)` | a fixed return type or one that depends on the call, such as `c => c.InputType` |
| `.TableInput()` | the function follows `\|` and receives the table before it |
| `.Implementation(i => …)` | the C# implementation, synchronous or `async` |
| `.Validate(c => …)` | custom validation while typing, returns an error message or `null` |
| `.Sql("…")` / `.Sql(c => …)` | optional SQL translation as a template or code |

`Returns` and `Implementation` are required.

```csharp
.AddFunction("isSuspicious", f => f
    .Parameter("text", DataType.String)
    .Returns(DataType.Bool)
    .Implementation(i => Suspicious.IsMatch(i.Get<string>("text") ?? ""))
    .Sql("({text} ~* 'casino|lotto|wette')"))
.AddFunction("shout", f => f
    .Parameter("text", DataType.String)
    .Parameter("suffix", DataType.String, isRequired: false)
    .Returns(DataType.String)
    .Implementation(i => i.Get<string>("text") + (i.Get<string>("suffix") ?? "!"))
    .Sql(c => $"({c["text"]} || {c.Or("suffix", "'!'")})"))
```

- With `.Sql`, the part of the query that uses the function can run in the database. Without a
  translation it runs in memory.
- In a template, `{name}` stands for the already translated arguments. Unknown names and optional
  parameters are an error at build time. For optional arguments or type-dependent SQL, use the
  code form with `SqlCall`.
- SQL and C# must return the same result. Otherwise the result depends on where that part of the
  query is executed.
- A ready-made `FunctionDefinition` can also be passed directly: `AddFunction(definition)`. This suits
  definitions shared by several engines.

### Replacing built-in functions

`ReplaceFunction(name, f => …)` starts with the built-in function, its implementation and its
SQL translation. You only change what you want to change:

```csharp
.ReplaceFunction("tolower", f => f.Sql("lower({text})"))
.ReplaceFunction("trim", f => f.WithoutSql())
.ReplaceFunction("trim", f => f
    .Implementation(i => i.Get<string>("text")?.Trim())
    .Sql("btrim({text}, E' \\t\\n')"))
```

- A new `Implementation` discards the inherited SQL translation, because it may change the meaning.
  If you want both, specify `.Sql(…)` afterwards.
- `.WithoutSql()` makes the function run in memory.
- Aggregations (`count`, `sum`, `avg`, `min`, `max`, `dcount`) cannot be replaced.

The dialects' built-in translations use the same templates and the same code form.
