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
        public static readonly TableDefinition Users = new("users",
        [
            new ColumnDefinition("name", ScalarType.String),
        ]);
        public static readonly LanguageModel Model = new(
            tables: [Transactions, Users],
            functions:
            [
                new FunctionDefinition("render", [new ParameterDefinition("title", ScalarType.String, IsRequired: false)], DataType.Opaque("Chart"), HasTableInput: true,
                    Implementation: i => $"Chart '{i.Get<string>("title")}' with {i.Table.Rows.Count} rows"),
                new FunctionDefinition("dedupe", [], c => c.InputType, HasTableInput: true,
                    Implementation: i => i.Table with { Rows = i.Table.Rows.DistinctBy(r => string.Join("\u0001", r)).ToList() }),
                new FunctionDefinition("fuzzy", [new ParameterDefinition("text", ScalarType.String)], DataType.Real,
                    Implementation: i => i.Get<string>("text") is { Length: > 0 } text ? text.Count("aeiouAEIOU".Contains) / (double)text.Length : null),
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
        };

        public static TableData GetData(TableDefinition table) => Data[table.Name];
    }
}
