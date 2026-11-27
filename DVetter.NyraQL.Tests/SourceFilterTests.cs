namespace DVetter.NyraQL.Tests
{
    public class SourceFilterTests
    {
        private static readonly TableData Stuff = new(
            [
                new ColumnDefinition("ts", DataType.DateTime),
                new ColumnDefinition("value", DataType.Long),
                new ColumnDefinition("kind", DataType.String),
                new ColumnDefinition("other", DataType.Long),
            ],
            [
                [new DateTime(2020, 1, 1), 50L, "a", 1L],
                [DateTime.UtcNow.AddDays(-10), 20L, "b", 2L],
                [DateTime.UtcNow.AddDays(-5), 3L, "a", 3L],
                [DateTime.UtcNow.AddDays(-1), 40L, null, 4L],
            ]);

        private sealed class Recorder
        {
            public TableSourceContext? Context { get; set; }
            public int Calls { get; set; }
        }

        private static (QueryEngine Engine, Recorder Recorder) Create()
        {
            var recorder = new Recorder();
            var engine = QueryEngine.Create(SqlDialect.Postgres)
                .AddTable("stuff", t => t
                    .Load(context =>
                    {
                        recorder.Context = context;
                        return Stuff.ToStream();
                    })
                    .Column("ts", DataType.DateTime)
                    .Column("value", DataType.Long)
                    .Column("kind", DataType.String)
                    .Column("other", DataType.Long))
                .AddFunction("counted", f => f
                    .Parameter("value", DataType.Long)
                    .Returns(DataType.Long)
                    .Implementation(i =>
                    {
                        recorder.Calls++;
                        return i.Get<long?>("value");
                    }))
                .AddParameter("min", DataType.Long)
                .Build();
            return (engine, recorder);
        }

        [Fact]
        public async Task TestPassesSimpleConditions()
        {
            var (engine, recorder) = Create();
            var result = await engine.RunAsync(
                "stuff | where ts >= ago(90d) and value > 10 and kind in (\"a\", \"b\") and 5 < value and other <= @min | project value",
                parameters: new Dictionary<string, object?> { ["min"] = 3L });

            Assert.True(result.IsSuccess, result.Error);
            Assert.Equal("value\n20", ResultWriter.Write(result.Value));

            var filters = recorder.Context!.Filters;
            Assert.Equal(5, filters.Count);
            Assert.Contains(filters, f => f is { Column: "ts", Operator: FilterOperator.GreaterThanOrEqual, Value: DateTime since } && Math.Abs((DateTime.UtcNow.AddDays(-90) - since).TotalMinutes) < 1);
            Assert.Contains(filters, f => f is { Column: "value", Operator: FilterOperator.GreaterThan, Value: 10L });
            Assert.Contains(filters, f => f is { Column: "kind", Operator: FilterOperator.In } && f.Values.SequenceEqual(new object?[] { "a", "b" }));
            Assert.Contains(filters, f => f is { Column: "value", Operator: FilterOperator.GreaterThan, Value: 5L });
            Assert.Contains(filters, f => f is { Column: "other", Operator: FilterOperator.LessThanOrEqual, Value: 3L });
            Assert.Equal(["ts", "value", "kind", "other"], recorder.Context.Columns);
        }

        [Fact]
        public async Task TestPassesOnlyNeededColumns()
        {
            var (engine, recorder) = Create();
            await engine.RunAsync("stuff | where value > 10 | project value");
            Assert.Equal(["value"], recorder.Context!.Columns);
        }

        [Fact]
        public async Task TestPassesFilterBehindExtend()
        {
            var (engine, recorder) = Create();
            var result = await engine.RunAsync("stuff | extend doubled = value * 2 | where value > 30 | project doubled");
            Assert.Equal("doubled\n100\n80", ResultWriter.Write(result.Value));
            Assert.Contains(recorder.Context!.Filters, f => f is { Column: "value", Operator: FilterOperator.GreaterThan, Value: 30L });
        }

        [Fact]
        public async Task TestPassesNullComparison()
        {
            var (engine, recorder) = Create();
            var result = await engine.RunAsync("stuff | where kind == null | project value");
            Assert.Equal("value\n40", ResultWriter.Write(result.Value));
            Assert.Contains(recorder.Context!.Filters, f => f is { Column: "kind", Operator: FilterOperator.Equal, Value: null });
        }

        [Fact]
        public async Task TestSkipsWhatItCannotDescribe()
        {
            var (engine, recorder) = Create();
            var result = await engine.RunAsync("stuff | where value > 10 or kind == \"a\" | where value > other | where not kind in (\"x\") | where value > counted(1) | count");

            Assert.Equal("count\n3", ResultWriter.Write(result.Value));
            Assert.Empty(recorder.Context!.Filters);
            Assert.Equal(3, recorder.Calls);
        }
    }
}
