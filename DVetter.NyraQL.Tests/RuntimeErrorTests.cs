namespace DVetter.NyraQL.Tests
{
    public class RuntimeErrorTests
    {
        private static readonly QueryEngine Engine = new(TestModel.Model, TestModel.Mapping);

        [Theory]
        [InlineData("users | project x = 1 / 0", "ivision by zero")]
        [InlineData("users | project x = 1 % 0", "ivision by zero")]
        [InlineData("users | project x = 9223372036854775807 + 1", "Value out of range")]
        [InlineData("users | project x = 9223372036854775807 * 2", "Value out of range")]
        [InlineData("users | project x = datetime(9999-12-31) + 365d", "Date or time out of range")]
        [InlineData("users | project x = tolong(toreal(\"1e30\"))", "Value out of range")]
        [InlineData("users | project x = todecimal(toreal(\"1e300\"))", "Value out of range")]
        [InlineData("users | project x = round(value: todecimal(\"79228162514264337593543950335\"), digits: -28)", "Value out of range")]
        [InlineData("users | project x = abs(-9223372036854775807 - 1)", "Value out of range")]
        [InlineData("categories | summarize s = sum(budget + 9223372036854774000)", "Value out of range")]
        [InlineData("transactions | project x = bin(value: bookedAt, size: 0s)", "bin size must be greater than zero")]
        [InlineData("categories | project x = bin(value: budget, size: 0)", "division by zero")]
        [InlineData("categories | project x = bin(value: toreal(budget), size: 0)", "division by zero")]
        [InlineData("categories | project x = bin(value: budget, size: toreal(0))", "division by zero")]
        [InlineData("users | project x = substring(text: name, start: 0, length: -1)", "negative substring length not allowed")]
        public async Task TestReportsRuntimeError(string code, string message)
        {
            var query = Engine.Prepare(code);
            Assert.True(query.CanExecute, query.Error ?? string.Join("\n", query.Diagnostics.Select(d => d.Message)));

            var error = await Assert.ThrowsAsync<QueryRuntimeException>(async () =>
                await TableStream.MaterializeAsync(await Engine.ExecuteInMemoryAsync(query, TestModel.GetData, TestModel.ParameterValues)));
            Assert.Contains(message, error.Message);
        }

        [Fact]
        public async Task TestRunAsyncReportsRuntimeErrorAsResult()
        {
            var engine = QueryEngine.Create(SqlDialect.Sqlite)
                .AddTable("numbers", t => t.Data(new TableData([new ColumnDefinition("n", DataType.Long)], [[1L], [0L]])))
                .Build();

            var result = await engine.RunAsync("numbers | project x = 10 / n");

            Assert.False(result.IsSuccess);
            Assert.Contains("ivision by zero", result.Error);
        }

        [Theory]
        [InlineData("minAmount", "abc", "must be a decimal")]
        [InlineData("since", "not a date", "must be a datetime")]
        [InlineData("window", 5L, "must be a timespan")]
        [InlineData("unknown", 1L, "Unknown parameter '@unknown'")]
        public void TestRejectsWrongParameterValue(string name, object value, string message)
        {
            var error = Assert.Throws<ArgumentException>(() => QueryParameters.Normalize(TestModel.Model, new Dictionary<string, object?> { [name] = value }));
            Assert.Contains(message, error.Message);
        }

        [Fact]
        public void TestAcceptsParameterNameWithAt()
        {
            var values = QueryParameters.Normalize(TestModel.Model, new Dictionary<string, object?> { ["@minAmount"] = 5 });
            Assert.Equal(5m, values["minAmount"]);
        }
    }
}
