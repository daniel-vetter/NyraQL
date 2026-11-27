namespace DVetter.NyraQL.Tests
{
    internal static class TestModel
    {
        public static readonly TableDefinition Transactions = new("transactions",
        [
            new ColumnDefinition("amount", DataType.Decimal),
            new ColumnDefinition("purpose", DataType.String),
            new ColumnDefinition("bookedAt", DataType.DateTime),
        ]);
        public static readonly OpaqueType Kpi = DataType.Opaque("Kpi");
        public static readonly TableDefinition Users = new("users",
        [
            new ColumnDefinition("name", DataType.String),
        ]);
        public static readonly TableDefinition Categories = new("categories",
        [
            new ColumnDefinition("purpose", DataType.String),
            new ColumnDefinition("category", DataType.String),
            new ColumnDefinition("budget", DataType.Long),
        ]);
        public static readonly LanguageModel Model = new(
            tables: [Transactions, Users, Categories],
            functions:
            [
                new FunctionDefinition
                {
                    Name = "render",
                    Parameters = [new ParameterDefinition("title", DataType.String, IsRequired: false)],
                    ReturnType = DataType.Opaque("Chart"),
                    HasTableInput = true,
                    Implementation = async i =>
                    {
                        var data = await i.Table.ToTableDataAsync(i.CancellationToken);
                        return $"Chart '{i.Get<string>("title")}' with {data.Rows.Count} rows";
                    },
                    Validate = c => c.InputColumns is { } columns && !columns.Any(column => column.Type is LongType or RealType or DecimalType) ? "render needs a numeric column" : null,
                },
                new FunctionDefinition
                {
                    Name = "dedupe",
                    ReturnTypeOf = c => c.InputType,
                    HasTableInput = true,
                    Implementation = FunctionImplementation.Sync(i => i.Table with { Rows = i.Table.Rows.DistinctBy(r => string.Join("\u0001", r)) }),
                },
                new FunctionDefinition
                {
                    Name = "kpi",
                    Parameters = [
                        new ParameterDefinition("value", DataType.AnyTable, Description: "The metric, one row with one column."),
                        new ParameterDefinition("title", DataType.String, Description: "Title of the tile."),
                        new ParameterDefinition("subtitle", DataType.String, IsRequired: false, Description: "Line below the value."),
                        new ParameterDefinition("negative", DataType.String, IsRequired: false, Description: "Color for values below 0."),
                        new ParameterDefinition("positive", DataType.String, IsRequired: false, Description: "Color for values above 0."),
                    ],
                    ReturnType = Kpi,
                    Description = "A tile with a metric.",
                    Implementation = FunctionImplementation.Sync(i => KpiTile.Create(
                        i.Get<TableData>("value")!, i.Get<string>("title")!, i.Get<string>("subtitle"), i.Get<string>("negative"), i.Get<string>("positive"))),
                    Validate = c => c.GetTableColumns("value") is { Count: not 1 } ? "'value' must have exactly one column" : null,
                },
                new FunctionDefinition
                {
                    Name = "kpis",
                    Parameters = [
                        new ParameterDefinition("first", Kpi, Description: "First tile."),
                        new ParameterDefinition("second", Kpi, IsRequired: false),
                        new ParameterDefinition("third", Kpi, IsRequired: false),
                    ],
                    ReturnType = DataType.Opaque("Kpis"),
                    Description = "Up to three tiles side by side.",
                    Implementation = FunctionImplementation.Sync(i => new KpiResult(
                        ((IEnumerable<string>)["first", "second", "third"]).Where(i.Has).Select(name => i.Get<KpiTile>(name)!).ToList())),
                },
                new FunctionDefinition
                {
                    Name = "trend",
                    Parameters = [
                        new ParameterDefinition("data", DataType.Table([new ColumnDefinition("day", DataType.DateTime), new ColumnDefinition("total", DataType.Decimal)]), Description: "Daily values."),
                        new ParameterDefinition("title", DataType.String),
                    ],
                    ReturnType = DataType.Opaque("Chart"),
                    Description = "A line chart of daily values.",
                    Implementation = FunctionImplementation.Sync(i => $"Trend '{i.Get<string>("title")}' with {i.Get<TableData>("data")!.Rows.Count} points"),
                },
                new FunctionDefinition
                {
                    Name = "sequence",
                    Parameters = [new ParameterDefinition("count", DataType.Long)],
                    ReturnType = DataType.Table([new ColumnDefinition("value", DataType.Long)]),
                    Implementation = FunctionImplementation.Sync(i => new TableData(
                        [new ColumnDefinition("value", DataType.Long)],
                        Enumerable.Range(1, (int)(i.Get<long?>("count") ?? 0)).Select(n => (IReadOnlyList<object?>)[(long)n]).ToList())),
                },
                new FunctionDefinition
                {
                    Name = "fuzzy",
                    Parameters = [new ParameterDefinition("text", DataType.String)],
                    ReturnType = DataType.Real,
                    Implementation = FunctionImplementation.Sync(i => i.Get<string>("text") is { Length: > 0 } text ? text.Count("aeiouAEIOU".Contains) / (double)text.Length : null),
                },
                new FunctionDefinition
                {
                    Name = "lookupUpper",
                    Parameters = [new ParameterDefinition("text", DataType.String)],
                    ReturnType = DataType.String,
                    Implementation = async i =>
                    {
                        await Task.Delay(1, i.CancellationToken);
                        return i.Get<string>("text")?.ToUpperInvariant();
                    },
                },
            ],
            parameters:
            [
                new QueryParameterDefinition("minAmount", DataType.Decimal, "Minimum amount"),
                new QueryParameterDefinition("since", DataType.DateTime, "Start of the period"),
                new QueryParameterDefinition("pattern", DataType.String, "Search text"),
                new QueryParameterDefinition("window", DataType.TimeSpan, "Time window"),
            ]);
        public static readonly IReadOnlyDictionary<string, object?> ParameterValues = new Dictionary<string, object?>
        {
            ["minAmount"] = 100,
            ["since"] = new DateTime(2026, 1, 10),
            ["pattern"] = "miete",
            ["window"] = TimeSpan.FromDays(10),
        };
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
            ]),
            new TableMapping("categories", "kategorien",
            [
                new ColumnMapping("purpose", "zweck"),
                new ColumnMapping("category", "kategorie"),
                new ColumnMapping("budget", "budget"),
            ]),
        ]);
        public static readonly IReadOnlyDictionary<string, TableData> Data = new Dictionary<string, TableData>
        {
            ["transactions"] = new(Transactions.Columns,
            [
                [1200.00m, "Miete Januar", new DateTime(2026, 1, 3)],
                [54.90m, "Supermarkt", new DateTime(2026, 1, 5)],
                [250.00m, "Versicherung 👍", new DateTime(2026, 1, 10)],
                [9.99m, "abo", new DateTime(2026, 1, 12)],
                [1200.00m, "Miete Februar", new DateTime(2026, 2, 3)],
                [null, "Unbekannt", new DateTime(2026, 2, 4)],
                [75.50m, null, new DateTime(2026, 2, 5)],
                [1200.00m, "Miete Januar", new DateTime(2026, 1, 3)],
            ]),
            ["users"] = new(Users.Columns,
            [
                ["Anna"],
                ["Bernd"],
            ]),
            ["categories"] = new(Categories.Columns,
            [
                ["Miete Januar", "Wohnen", 1500L],
                ["Miete Februar", "Wohnen", 1500L],
                ["Supermarkt", "Essen", 400L],
                ["abo", "Freizeit", 50L],
                ["abo", "Abos", 20L],
                ["Kino", "Freizeit", 30L],
                [null, "Ohne Zweck", null],
            ]),
        };

        public static TableStream GetData(TableDefinition table) => Data[table.Name].ToStream();
    }
}
