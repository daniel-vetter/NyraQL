namespace MyKusto.Tests
{
    internal static class TestModel
    {
        public static readonly TableDefinition Transactions = new("transactions",
        [
            new ColumnDefinition("amount", ScalarType.Decimal),
            new ColumnDefinition("purpose", ScalarType.String),
            new ColumnDefinition("bookedAt", ScalarType.DateTime),
        ]);
        public static readonly OpaqueDataType Kpi = DataType.Opaque("Kpi");
        public static readonly TableDefinition Users = new("users",
        [
            new ColumnDefinition("name", ScalarType.String),
        ]);
        public static readonly TableDefinition Categories = new("categories",
        [
            new ColumnDefinition("purpose", ScalarType.String),
            new ColumnDefinition("category", ScalarType.String),
            new ColumnDefinition("budget", ScalarType.Long),
        ]);
        public static readonly LanguageModel Model = new(
            tables: [Transactions, Users, Categories],
            functions:
            [
                new FunctionDefinition("render", [new ParameterDefinition("title", ScalarType.String, IsRequired: false)], DataType.Opaque("Chart"), HasTableInput: true,
                    Implementation: async i =>
                    {
                        var data = await i.Table.ToTableDataAsync(i.CancellationToken);
                        return $"Chart '{i.Get<string>("title")}' with {data.Rows.Count} rows";
                    }),
                new FunctionDefinition("dedupe", [], c => c.InputType, HasTableInput: true,
                    Implementation: FunctionImplementation.Sync(i => i.Table with { Rows = i.Table.Rows.DistinctBy(r => string.Join("\u0001", r)) })),
                new FunctionDefinition("kpi",
                [
                    ParameterDefinition.Table("value", description: "Die Kennzahl, eine Zeile mit einer Spalte."),
                    new ParameterDefinition("title", ScalarType.String, Description: "Überschrift der Kachel."),
                    new ParameterDefinition("subtitle", ScalarType.String, IsRequired: false, Description: "Zeile unter dem Wert."),
                    new ParameterDefinition("negative", ScalarType.String, IsRequired: false, Description: "Farbe für Werte unter 0."),
                    new ParameterDefinition("positive", ScalarType.String, IsRequired: false, Description: "Farbe für Werte über 0."),
                ], Kpi, Description: "Eine Kachel mit einer Kennzahl.",
                    Implementation: FunctionImplementation.Sync(i => KpiTile.Create(
                        i.Get<TableData>("value")!, i.Get<string>("title")!, i.Get<string>("subtitle"), i.Get<string>("negative"), i.Get<string>("positive"))))
                {
                    Validate = c => c.GetTableColumns("value") is { Count: not 1 } ? "'value' must have exactly one column" : null,
                },
                new FunctionDefinition("kpis",
                [
                    ParameterDefinition.Of("first", Kpi, description: "Erste Kachel."),
                    ParameterDefinition.Of("second", Kpi, isRequired: false),
                    ParameterDefinition.Of("third", Kpi, isRequired: false),
                ], DataType.Opaque("Kpis"), Description: "Bis zu drei Kacheln nebeneinander.",
                    Implementation: FunctionImplementation.Sync(i => new KpiResult(
                        ((IEnumerable<string>)["first", "second", "third"]).Where(i.Has).Select(name => i.Get<KpiTile>(name)!).ToList()))),
                new FunctionDefinition("sequence", [new ParameterDefinition("count", ScalarType.Long)], DataType.Table([new ColumnDefinition("value", ScalarType.Long)]),
                    Implementation: FunctionImplementation.Sync(i => new TableData(
                        [new ColumnDefinition("value", ScalarType.Long)],
                        Enumerable.Range(1, (int)(i.Get<long?>("count") ?? 0)).Select(n => (IReadOnlyList<object?>)[(long)n]).ToList()))),
                new FunctionDefinition("fuzzy", [new ParameterDefinition("text", ScalarType.String)], DataType.Real,
                    Implementation: FunctionImplementation.Sync(i => i.Get<string>("text") is { Length: > 0 } text ? text.Count("aeiouAEIOU".Contains) / (double)text.Length : null)),
                new FunctionDefinition("lookupUpper", [new ParameterDefinition("text", ScalarType.String)], DataType.String,
                    Implementation: async i =>
                    {
                        await Task.Delay(1, i.CancellationToken);
                        return i.Get<string>("text")?.ToUpperInvariant();
                    }),
            ],
            parameters:
            [
                new QueryParameterDefinition("minAmount", ScalarType.Decimal, "Mindestbetrag"),
                new QueryParameterDefinition("since", ScalarType.DateTime, "Beginn des Zeitraums"),
                new QueryParameterDefinition("pattern", ScalarType.String, "Suchtext"),
                new QueryParameterDefinition("window", ScalarType.TimeSpan, "Zeitfenster"),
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
