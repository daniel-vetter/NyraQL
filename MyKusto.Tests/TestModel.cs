namespace MyKusto.Tests
{
    internal static class TestModel
    {
        public static readonly LanguageModel Model = new(
            tables:
            [
                new TableDefinition("transactions",
                [
                    new ColumnDefinition("amount", ScalarType.Decimal),
                    new ColumnDefinition("purpose", ScalarType.String),
                    new ColumnDefinition("bookedAt", ScalarType.DateTime),
                ]),
                new TableDefinition("users",
                [
                    new ColumnDefinition("name", ScalarType.String),
                ]),
            ],
            functions:
            [
                new FunctionDefinition("render", [new ParameterDefinition("title", ScalarType.String, IsRequired: false)], DataType.Opaque("Chart"), HasTableInput: true),
                new FunctionDefinition("dedupe", [], c => c.InputType, HasTableInput: true),
                new FunctionDefinition("fuzzy", [new ParameterDefinition("text", ScalarType.String)], DataType.Real),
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
    }
}
