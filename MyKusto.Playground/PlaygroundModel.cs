using MyKusto;

namespace MyKusto.Playground
{
    public sealed record ChartResult(string Title, IReadOnlyList<(string Label, double Value)> Bars);

    public static class PlaygroundModel
    {
        public static readonly TableDefinition Transactions = new("transactions",
        [
            new ColumnDefinition("amount", DataType.Decimal),
            new ColumnDefinition("purpose", DataType.String),
            new ColumnDefinition("bookedAt", DataType.DateTime),
        ]);
        public static readonly TableDefinition Users = new("users",
        [
            new ColumnDefinition("name", DataType.String),
            new ColumnDefinition("email", DataType.String),
        ]);
        public static readonly TableDefinition Categories = new("categories",
        [
            new ColumnDefinition("purpose", DataType.String),
            new ColumnDefinition("category", DataType.String),
        ]);
        public static readonly IReadOnlyDictionary<string, object?> ParameterValues = new Dictionary<string, object?>
        {
            ["minAmount"] = 100m,
            ["since"] = new DateTime(2026, 1, 1),
        };
        public static readonly QueryEngine Engine = Configure(SqlDialect.Postgres).Build();
        public static readonly QueryEngine SqliteEngine = Configure(SqlDialect.Sqlite).Build();
        public static LanguageService Language => Engine.LanguageService;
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
            ["categories"] = new(Categories.Columns,
            [
                ["Miete Januar", "Wohnen"],
                ["Miete Februar", "Wohnen"],
                ["Miete März", "Wohnen"],
                ["Supermarkt", "Essen"],
                ["Streaming Abo", "Freizeit"],
                ["Werkstatt", "Auto"],
                ["Versicherung", "Auto"],
            ]),
        };

        public static TableStream GetData(TableDefinition table) => Data[table.Name].ToStream();

        private static QueryEngineBuilder Configure(SqlDialect dialect) => QueryEngine.Create(dialect)
            .AddSqlTable("transactions", t => t
                .Sql("SELECT * FROM tbl_buchungen")
                .AddColumn("amount", DataType.Decimal, sqlName: "betrag")
                .AddColumn("purpose", DataType.String, sqlName: "zweck")
                .AddColumn("bookedAt", DataType.DateTime, sqlName: "gebucht_am"))
            .AddSqlTable("users", t => t
                .Sql("SELECT * FROM benutzer")
                .AddColumn("name", DataType.String)
                .AddColumn("email", DataType.String, sqlName: "e_mail"))
            .AddSqlTable("categories", t => t
                .Sql("SELECT * FROM kategorien")
                .AddColumn("purpose", DataType.String, sqlName: "zweck")
                .AddColumn("category", DataType.String, sqlName: "kategorie"))
            .AddFunction("renderBarChart", f => f
                .Description("Zeigt das Ergebnis der Query als Balkendiagramm an: die erste Text- oder Datumsspalte als Beschriftung, die erste Zahlenspalte als Balkenlänge.")
                .TableInput()
                .Parameter("title", DataType.String, isRequired: false, description: "Überschrift über dem Diagramm.")
                .Returns(DataType.Opaque("Chart"))
                .Validate(ValidateBarChart)
                .Implementation(RenderBarChartAsync))
            .AddFunction("isSuspicious", f => f
                .Description("Prüft asynchron (simulierter Dienstaufruf), ob ein Verwendungszweck verdächtig aussieht.")
                .Parameter("text", DataType.String, description: "Der Verwendungszweck, der geprüft wird.")
                .Returns(DataType.Bool)
                .Implementation(IsSuspiciousAsync))
            .AddFunction("dedupe", f => f
                .Description("Entfernt doppelte Zeilen.")
                .TableInput()
                .Returns(c => c.InputType)
                .Implementation(i => i.Table with { Rows = i.Table.Rows.DistinctBy(r => string.Join("\u0001", r)) }))
            .AddParameter("minAmount", DataType.Decimal, "Mindestbetrag, den die Anwendung vorgibt.")
            .AddParameter("since", DataType.DateTime, "Beginn des Zeitraums, den die Anwendung vorgibt.");

        private static async ValueTask<object?> IsSuspiciousAsync(FunctionInvocation invocation)
        {
            await Task.Delay(1, invocation.CancellationToken);
            var text = invocation.Get<string>("text");
            if (text == null)
                return null;
            return text.Contains("bitcoin", StringComparison.OrdinalIgnoreCase) || text.Contains("casino", StringComparison.OrdinalIgnoreCase);
        }

        private static string? ValidateBarChart(ReturnTypeContext context)
        {
            if (context.InputColumns is not { } columns)
                return null;
            if (!columns.Any(IsLabel))
                return "renderBarChart needs a string or datetime column for the labels";
            if (!columns.Any(c => c.Type is LongType or RealType or DecimalType))
                return "renderBarChart needs a numeric column for the bars";
            return null;
        }

        private static async ValueTask<object?> RenderBarChartAsync(FunctionInvocation invocation)
        {
            var table = await invocation.Table.ToTableDataAsync(invocation.CancellationToken);
            var label = table.Columns.ToList().FindIndex(c => c.Type is StringType);
            if (label < 0)
                label = table.Columns.ToList().FindIndex(IsLabel);
            var value = table.Columns.ToList().FindIndex(c => c.Type is LongType or RealType or DecimalType);
            var format = label >= 0 && table.Columns[label].Type is DateTimeType ? ChooseFormat(table.Rows.Select(r => r[label]).OfType<DateTime>()) : null;
            var bars = table.Rows
                .Select(row => (
                    Label: label < 0 ? "" : row[label] is DateTime date && format != null ? format.Format(date) : row[label]?.ToString() ?? "",
                    Value: value >= 0 && row[value] != null ? Convert.ToDouble(row[value]) : 0))
                .ToList();
            return new ChartResult(invocation.Get<string>("title") ?? "", bars);
        }

        private static bool IsLabel(ColumnDefinition column) => column.Type is StringType or DateTimeType;

        private static DateTimeFormat ChooseFormat(IEnumerable<DateTime> values)
        {
            var dates = values.ToList();
            if (dates.All(d => d.TimeOfDay == TimeSpan.Zero && d.Day == 1))
                return DateTimeFormat.Parse("yyyy-MM");
            if (dates.All(d => d.TimeOfDay == TimeSpan.Zero))
                return DateTimeFormat.Parse("yyyy-MM-dd");
            return DateTimeFormat.Parse("yyyy-MM-dd HH:mm");
        }
    }
}
