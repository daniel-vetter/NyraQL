using MyKusto;

namespace MyKusto.Playground
{
    public sealed record ChartResult(string Title, IReadOnlyList<(string Label, double Value)> Bars);

    public static class PlaygroundModel
    {
        public static readonly TableDefinition Transactions = new("transactions",
        [
            new ColumnDefinition("amount", ScalarType.Decimal),
            new ColumnDefinition("purpose", ScalarType.String),
            new ColumnDefinition("bookedAt", ScalarType.DateTime),
        ]);
        public static readonly TableDefinition Users = new("users",
        [
            new ColumnDefinition("name", ScalarType.String),
            new ColumnDefinition("email", ScalarType.String),
        ]);
        public static readonly LanguageModel Model = new(
            tables: [Transactions, Users],
            functions:
            [
                new FunctionDefinition("renderBarChart",
                [
                    new ParameterDefinition("title", ScalarType.String, IsRequired: false, Description: "Überschrift über dem Diagramm."),
                ], DataType.Opaque("Chart"), HasTableInput: true, Description: "Zeigt das Ergebnis der Query als Balkendiagramm an.", Implementation: RenderBarChart),
                new FunctionDefinition("isSuspicious",
                [
                    new ParameterDefinition("text", ScalarType.String, Description: "Der Verwendungszweck, der geprüft wird."),
                ], DataType.Bool, Description: "Prüft in C#, ob ein Verwendungszweck verdächtig aussieht.", Implementation: IsSuspicious),
                new FunctionDefinition("dedupe", [], c => c.InputType, HasTableInput: true, Description: "Entfernt doppelte Zeilen.",
                    Implementation: i => i.Table with { Rows = i.Table.Rows.DistinctBy(r => string.Join("\u0001", r)).ToList() }),
            ]);
        public static readonly SqlMapping Mapping = new(
        [
            new TableMapping("transactions", "tbl_buchungen",
            [
                new ColumnMapping("amount", "betrag"),
                new ColumnMapping("purpose", "zweck"),
                new ColumnMapping("bookedAt", "gebucht_am"),
            ]),
            new TableMapping("users", "benutzer",
            [
                new ColumnMapping("name", "name"),
                new ColumnMapping("email", "e_mail"),
            ]),
        ]);
        public static readonly QueryEngine Engine = new(Model, Mapping);
        private static readonly Dictionary<string, TableData> Data = new()
        {
            ["transactions"] = new(Transactions.Columns,
            [
                [1200.00m, "Miete Januar", new DateTime(2026, 1, 3)],
                [54.90m, "Supermarkt", new DateTime(2026, 1, 5)],
                [250.00m, "Versicherung", new DateTime(2026, 1, 10)],
                [9.99m, "Streaming Abo", new DateTime(2026, 1, 12)],
                [500.00m, "Bitcoin Kauf", new DateTime(2026, 1, 20)],
                [1200.00m, "Miete Februar", new DateTime(2026, 2, 3)],
                [320.00m, "Casino Royal", new DateTime(2026, 2, 8)],
                [180.00m, "Werkstatt", new DateTime(2026, 2, 14)],
                [75.50m, null, new DateTime(2026, 2, 15)],
                [1200.00m, "Miete März", new DateTime(2026, 3, 3)],
            ]),
            ["users"] = new(Users.Columns,
            [
                ["Anna", "anna@example.com"],
                ["Bernd", "bernd@example.com"],
            ]),
        };

        public static TableData GetData(TableDefinition table) => Data[table.Name];

        private static object? IsSuspicious(FunctionInvocation invocation)
        {
            var text = invocation.Get<string>("text");
            if (text == null)
                return null;
            return text.Contains("bitcoin", StringComparison.OrdinalIgnoreCase) || text.Contains("casino", StringComparison.OrdinalIgnoreCase);
        }

        private static object? RenderBarChart(FunctionInvocation invocation)
        {
            var table = invocation.Table;
            var label = table.Columns.ToList().FindIndex(c => c.Type == ScalarType.String);
            var value = table.Columns.ToList().FindIndex(c => c.Type is ScalarType.Long or ScalarType.Real or ScalarType.Decimal);
            var bars = table.Rows
                .Select(row => (
                    Label: label >= 0 ? row[label]?.ToString() ?? "" : "",
                    Value: value >= 0 && row[value] != null ? Convert.ToDouble(row[value]) : 0))
                .ToList();
            return new ChartResult(invocation.Get<string>("title") ?? "", bars);
        }
    }
}
