using MyKusto;
using MyKusto.Sample;
using Spectre.Console;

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
    .Build();

var code = args.Length > 0 ? string.Join(' ', args) : """
    transactions
    | where bookedAt >= datetime(2026-01-01)
    | summarize total = sum(value: net(amount)), n = count() by purpose
    | sort by total desc
    """;

AnsiConsole.MarkupLine(ScriptHighlighter.ToMarkup(engine.LanguageService, code));
AnsiConsole.WriteLine();
AnsiConsole.MarkupLine($"[grey]{Markup.Escape(engine.Prepare(code).Sql?.Sql ?? "(kein SQL)")}[/]");
AnsiConsole.WriteLine();

var result = await engine.RunAsync(code, connection, context: new Dictionary<string, object?> { ["tenant"] = 1L });
if (!result.IsSuccess)
{
    foreach (var diagnostic in result.Diagnostics)
        AnsiConsole.MarkupLine($"[red]Zeichen {diagnostic.Start}:[/] {Markup.Escape(diagnostic.Message)}");
    if (result.Diagnostics.Count == 0)
        AnsiConsole.MarkupLine($"[red]{Markup.Escape(result.Error ?? "")}[/]");
}
else if (result.Value is TableData data)
{
    var table = new Table().BorderColor(Color.Grey);
    foreach (var column in data.Columns)
        table.AddColumn(new TableColumn($"[bold deepskyblue1]{Markup.Escape(column.Name)}[/]") { Alignment = column.Type is LongType or DecimalType or RealType ? Justify.Right : Justify.Left });
    foreach (var row in data.Rows)
        table.AddRow(row.Select(value => value switch
        {
            null => "[grey]null[/]",
            string text => Markup.Escape(text),
            long or decimal or double => $"[green]{Markup.Escape(ResultWriter.FormatValue(value))}[/]",
            _ => $"[lightsteelblue]{Markup.Escape(ResultWriter.FormatValue(value))}[/]",
        }).ToArray());
    AnsiConsole.Write(table);
}
else
{
    AnsiConsole.WriteLine(ResultWriter.FormatValue(result.Value));
}
