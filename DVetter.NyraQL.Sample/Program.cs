using DVetter.NyraQL;
using DVetter.NyraQL.Sample;

await using var connection = await SampleDatabase.CreateAsync();

var engine = QueryEngine.Create(SqlDialect.Detect(connection))
    .AddTable("transactions", t => t
        .Sql("SELECT * FROM buchungen WHERE mandant = {tenant}")
        .Column("amount", DataType.Decimal, sqlName: "betrag")
        .Column("purpose", DataType.String, sqlName: "zweck")
        .Column("bookedAt", DataType.DateTime, sqlName: "gebucht_am"))
    .AddFunction("net", f => f
        .Description("Amount excluding 19% VAT.")
        .Parameter("value", DataType.Decimal)
        .Returns(DataType.Decimal)
        .Implementation(i => i.Get<decimal?>("value") / 1.19m)
        .Sql("({value} / 1.19)"))
    .Build();

var code = """
    transactions
    | where bookedAt >= datetime(2026-01-01)
    | summarize total = sum(value: net(amount)), n = count() by purpose
    | sort by total desc
    """;

var query = engine.Prepare(code);
var result = await engine.RunAsync(query, connection, context: new Dictionary<string, object?> { ["tenant"] = 1L });

ConsoleOutput.WriteScript(engine.LanguageService, code);
ConsoleOutput.WriteSql(query.Sql?.Sql);
ConsoleOutput.WriteResult(result);
