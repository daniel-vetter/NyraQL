using MyKusto;
using MyKusto.Sample;

await using var connection = await SampleDatabase.CreateAsync();

var net = new FunctionDefinition
{
    Name = "net",
    Parameters = [new ParameterDefinition("value", DataType.Decimal)],
    ReturnType = DataType.Decimal,
    Description = "Betrag ohne 19 % Umsatzsteuer.",
    Implementation = FunctionImplementation.Sync(i => i.Get<decimal?>("value") / 1.19m),
    Sql = "({value} / 1.19)",
};

var engine = QueryEngine.Create(SqlDialect.Detect(connection))
    .AddTable("transactions", new SqlTableSource
    {
        Sql = "SELECT * FROM buchungen WHERE mandant = {tenant}",
        Columns =
        [
            new SqlColumn { Name = "amount", Type = DataType.Decimal, SqlName = "betrag" },
            new SqlColumn { Name = "purpose", Type = DataType.String, SqlName = "zweck" },
            new SqlColumn { Name = "bookedAt", Type = DataType.DateTime, SqlName = "gebucht_am" },
        ],
    })
    .AddFunction(net)
    .RequireContext()
    .Build();

var code = args.Length > 0 ? string.Join(' ', args) : """
    transactions
    | where bookedAt >= datetime(2026-01-01)
    | summarize total = sum(value: net(amount)), n = count() by purpose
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
