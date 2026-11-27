namespace DVetter.NyraQL.Tests
{
    public class StreamingTests
    {
        private static readonly QueryEngine Engine = new(TestModel.Model, TestModel.Mapping);

        [Fact]
        public async Task TestRowsAreReadOnlyWhenNeeded()
        {
            var counter = new CountingSource();
            var query = Engine.Prepare("transactions | where amount > 100 | extend upper = lookupUpper(text: purpose)");

            var result = (TableStream)(await Engine.ExecuteInMemoryAsync(query, counter.GetData))!;
            Assert.Equal(0, counter.RowsRead);

            await foreach (var row in result.Rows)
            {
                Assert.Equal("MIETE JANUAR", row[3]);
                break;
            }
            Assert.Equal(1, counter.RowsRead);
        }

        [Fact]
        public async Task TestCancellationStopsTheStream()
        {
            using var cancellation = new CancellationTokenSource();
            var query = Engine.Prepare("transactions | extend upper = lookupUpper(text: purpose)");
            var result = (TableStream)(await Engine.ExecuteInMemoryAsync(query, TestModel.GetData, cancellationToken: cancellation.Token))!;

            var read = 0;
            await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            {
                await foreach (var _ in result.Rows)
                {
                    read++;
                    cancellation.Cancel();
                }
            });
            Assert.Equal(1, read);
        }

        [Fact]
        public async Task TestFunctionWithTableInputConsumesTheStream()
        {
            var counter = new CountingSource();
            var query = Engine.Prepare("transactions | dedupe() | render(title: \"x\")");
            var result = await Engine.ExecuteInMemoryAsync(query, counter.GetData);
            Assert.Equal("Chart 'x' with 7 rows", result);
            Assert.Equal(TestModel.Data["transactions"].Rows.Count, counter.RowsRead);
        }

        private sealed class CountingSource
        {
            public int RowsRead { get; private set; }

            public TableStream GetData(TableDefinition table) => new(table.Columns, ReadAsync(TestModel.Data[table.Name]));

            private async IAsyncEnumerable<IReadOnlyList<object?>> ReadAsync(TableData data)
            {
                foreach (var row in data.Rows)
                {
                    await Task.Yield();
                    RowsRead++;
                    yield return row;
                }
            }
        }
    }
}
