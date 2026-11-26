using MyKusto;
using MyKusto.Sample;

await using var connection = await SampleDatabase.CreateAsync();

var engine = QueryEngine.Create(SqlDialect.Detect(connection))
    .AddSqlTable("transactions", t => t
        .Sql("SELECT * FROM buchungen WHERE mandant = {tenant}")
        .AddColumn("amount", DataType.Decimal, sqlName: "betrag")
        .AddColumn("purpose", DataType.String, sqlName: "zweck")
        .AddColumn("bookedAt", DataType.DateTime, sqlName: "gebucht_am"))
    .AddFunction("net", f => f
        .Description("Betrag ohne 19 % Umsatzsteuer.")
        .Parameter("value", DataType.Decimal)
        .Returns(DataType.Decimal)
        .Implementation(i => i.Get<decimal?>("value") / 1.19m)
        .Sql("({value} / 1.19)"))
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
