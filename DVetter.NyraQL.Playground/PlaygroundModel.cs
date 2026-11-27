using DVetter.NyraQL;

namespace DVetter.NyraQL.Playground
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
        private static readonly string[] Currencies = ["USD", "GBP", "CHF", "JPY"];
        private static readonly DateTime Today = DateTime.UtcNow.Date;
        private static readonly AsyncLocal<List<SourceLoad>?> Loads = new();
        private static readonly TableData Rates = new(
            [
                new ColumnDefinition("day", DataType.DateTime),
                new ColumnDefinition("currency", DataType.String),
                new ColumnDefinition("rate", DataType.Decimal),
            ],
            Enumerable.Range(0, 180)
                .SelectMany(day => Currencies.Select((currency, i) => (IReadOnlyList<object?>)
                [
                    Today.AddDays(-day),
                    currency,
                    Math.Round(new[] { 1.08m, 0.86m, 0.94m, 162m }[i] * (1 + (decimal)Math.Sin(day / 9.0 + i) / 40), 4),
                ]))
                .ToList());
        public static readonly QueryEngine Engine = Configure(SqlDialect.Postgres).Build();
        public static readonly QueryEngine SqliteEngine = Configure(SqlDialect.Sqlite).Build();
        public static LanguageService Language => Engine.LanguageService;
        private static readonly (string? Purpose, decimal Min, decimal Max)[] Purposes =
        [
            ("Miete", 1200m, 1200m),
            ("Supermarkt", 10m, 180m),
            ("Restaurant", 15m, 140m),
            ("Versicherung", 80m, 400m),
            ("Streaming Abo", 9.99m, 17.99m),
            ("Bitcoin Kauf", 100m, 2000m),
            ("Casino Royal", 50m, 900m),
            ("Werkstatt", 120m, 1500m),
            ("Tanken", 30m, 110m),
            (null, 5m, 300m),
        ];
        private static readonly Dictionary<string, TableData> Data = new()
        {
            ["transactions"] = new(Transactions.Columns, CreateTransactions()),
            ["users"] = new(Users.Columns,
            [
                ["Anna", "anna@example.com"],
                ["Bernd", "bernd@example.com"],
            ]),
            ["categories"] = new(Categories.Columns,
            [
                ["Miete", "Wohnen"],
                ["Supermarkt", "Essen"],
                ["Restaurant", "Essen"],
                ["Streaming Abo", "Freizeit"],
                ["Werkstatt", "Auto"],
                ["Tanken", "Auto"],
                ["Versicherung", "Auto"],
            ]),
        };

        public static IReadOnlyList<SeedTable> SeedTables { get; } =
        [
            new SeedTable { SqlName = "tbl_buchungen", SqlColumns = ["betrag", "zweck", "gebucht_am"], Data = Data["transactions"] },
            new SeedTable { SqlName = "benutzer", SqlColumns = ["name", "e_mail"], Data = Data["users"] },
            new SeedTable { SqlName = "kategorien", SqlColumns = ["zweck", "kategorie"], Data = Data["categories"] },
        ];

        private static List<IReadOnlyList<object?>> CreateTransactions()
        {
            var random = new Random(42);
            var start = Today.AddDays(-730);
            return Enumerable.Range(0, 10000)
                .Select(i =>
                {
                    var (purpose, min, max) = Purposes[random.Next(Purposes.Length)];
                    var amount = Math.Round(min + (decimal)random.NextDouble() * (max - min), 2);
                    return (IReadOnlyList<object?>)[amount, purpose, start.AddMinutes(i * 105 + random.Next(100))];
                })
                .ToList();
        }

        public static List<SourceLoad> TrackLoads() => Loads.Value = [];

        private static TableStream LoadRates(TableSourceContext context)
        {
            var query = new List<string>();
            var rows = Rates.Rows.AsEnumerable();
            foreach (var filter in context.Filters)
            {
                switch (filter)
                {
                    case { Column: "currency", Operator: FilterOperator.Equal, Value: string currency }:
                        query.Add($"currency={currency}");
                        rows = rows.Where(r => (string?)r[1] == currency);
                        break;
                    case { Column: "currency", Operator: FilterOperator.In }:
                        var currencies = filter.Values.OfType<string>().ToList();
                        query.Add($"currency={string.Join(",", currencies)}");
                        rows = rows.Where(r => currencies.Contains((string)r[1]!));
                        break;
                    case { Column: "day", Operator: FilterOperator.GreaterThan or FilterOperator.GreaterThanOrEqual, Value: DateTime from }:
                        query.Add($"from={from:yyyy-MM-dd}");
                        rows = rows.Where(r => (DateTime)r[0]! >= from.Date);
                        break;
                    case { Column: "day", Operator: FilterOperator.LessThan or FilterOperator.LessThanOrEqual, Value: DateTime to }:
                        query.Add($"to={to:yyyy-MM-dd}");
                        rows = rows.Where(r => (DateTime)r[0]! <= to);
                        break;
                }
            }
            if (context.Columns.Count < Rates.Columns.Count)
                query.Add($"fields={string.Join(",", context.Columns)}");
            var result = new TableData(Rates.Columns, rows.ToList());
            Loads.Value?.Add(new SourceLoad
            {
                Table = "rates",
                Request = "GET https://rates.example.com/v1/rates" + (query.Count == 0 ? "" : "?" + string.Join("&", query)),
                Columns = context.Columns,
                Filters = context.Filters,
                Rows = result.Rows.Count,
            });
            return result.ToStream();
        }

        private static QueryEngineBuilder Configure(SqlDialect dialect) => QueryEngine.Create(dialect)
            .AddTable("transactions", t => t
                .Sql("SELECT * FROM tbl_buchungen")
                .Column("amount", DataType.Decimal, sqlName: "betrag")
                .Column("purpose", DataType.String, sqlName: "zweck")
                .Column("bookedAt", DataType.DateTime, sqlName: "gebucht_am"))
            .AddTable("users", t => t
                .Sql("SELECT * FROM benutzer")
                .Column("name", DataType.String)
                .Column("email", DataType.String, sqlName: "e_mail"))
            .AddTable("categories", t => t
                .Sql("SELECT * FROM kategorien")
                .Column("purpose", DataType.String, sqlName: "zweck")
                .Column("category", DataType.String, sqlName: "kategorie"))
            .AddTable("rates", t => t
                .Load(LoadRates)
                .Column("day", DataType.DateTime)
                .Column("currency", DataType.String)
                .Column("rate", DataType.Decimal))
            .AddFunction("renderBarChart", f => f
                .Description("Shows the query result as a bar chart: the first text or date column as labels, the first numeric column as bar lengths.")
                .TableInput()
                .Parameter("title", DataType.String, isRequired: false, description: "Title shown above the chart.")
                .Returns(DataType.Opaque("Chart"))
                .Validate(ValidateBarChart)
                .Implementation(RenderBarChartAsync))
            .AddFunction("isSuspicious", f => f
                .Description("Checks asynchronously (simulated service call) whether a payment purpose looks suspicious.")
                .Parameter("text", DataType.String, description: "The payment purpose to check.")
                .Returns(DataType.Bool)
                .Implementation(IsSuspiciousAsync))
            .AddFunction("dedupe", f => f
                .Description("Removes duplicate rows.")
                .TableInput()
                .Returns(c => c.InputType)
                .Implementation(i => i.Table with { Rows = i.Table.Rows.DistinctBy(r => string.Join("\u0001", r)) }))
            .AddParameter("minAmount", DataType.Decimal, "Minimum amount set by the application.")
            .AddParameter("since", DataType.DateTime, "Start of the period set by the application.");

        private static async ValueTask<object?> IsSuspiciousAsync(FunctionInvocation invocation)
        {
            await Task.Yield();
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
