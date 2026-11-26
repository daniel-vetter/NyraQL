using MyKusto;
using MyKusto.Sample;

await using var connection = await SampleDatabase.CreateAsync();

var categories = new TableData(
    [new ColumnDefinition("purpose", DataType.String), new ColumnDefinition("category", DataType.String)],
    [["Miete", "Wohnen"], ["Supermarkt", "Essen"], ["Streaming", "Freizeit"]]);

var net = new FunctionDefinition("net", [new ParameterDefinition("value", DataType.Decimal)], DataType.Decimal,
    Description: "Betrag ohne 19 % Umsatzsteuer.",
    Implementation: FunctionImplementation.Sync(i => i.Get<decimal?>("value") / 1.19m));

var engine = QueryEngine.Create(SqlDialect.Detect(connection))
    .AddTable("transactions",
        [new ColumnDefinition("amount", DataType.Decimal), new ColumnDefinition("purpose", DataType.String), new ColumnDefinition("bookedAt", DataType.DateTime)],
        new SqlTableSource("SELECT betrag AS amount, zweck AS purpose, gebucht_am AS bookedAt FROM buchungen WHERE mandant = {tenant}"))
    .AddTable("categories", categories.Columns, new InMemoryTableSource(categories))
    .AddFunction(net, sql: "({value} / 1.19)")
    .RequireContext()
    .Build();

var code = args.Length > 0 ? string.Join(' ', args) : """
    transactions
    | where bookedAt >= datetime(2026-01-01)
    | join left categories on purpose
    | summarize total = sum(value: net(amount)), n = count() by category
    | sort by total desc
    """;

Console.WriteLine(code);
Console.WriteLine();
Console.WriteLine(engine.Prepare(code).Sql?.Sql ?? "(kein SQL)");
Console.WriteLine();

var result = await engine.RunAsync(code, connection, context: new Dictionary<string, object?> { ["tenant"] = 1L });
Console.WriteLine(result.IsSuccess
    ? ResultWriter.Write(result.Value)
    : string.Join("\n", result.Diagnostics.Select(d => $"Zeichen {d.Start}: {d.Message}").Append(result.Error)));
