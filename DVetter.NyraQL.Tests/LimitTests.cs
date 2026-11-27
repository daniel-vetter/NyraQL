using System.Runtime.CompilerServices;
using Microsoft.Data.Sqlite;

namespace DVetter.NyraQL.Tests
{
    public class LimitTests
    {
        [Fact]
        public async Task TestTooManyResultRowsAreAnError()
        {
            var engine = new QueryEngine(TestModel.Model, TestModel.Mapping, dialect: SqlDialect.Sqlite, limits: new ExecutionLimits(MaxResultRows: 3));
            var query = engine.Prepare("transactions | project purpose");
            Assert.Contains("LIMIT 4", query.Sql!.Sql);

            await using var connection = await SqliteTestDatabase.CreateAsync();
            await Assert.ThrowsAsync<QueryLimitException>(async () => await TableStream.MaterializeAsync(await engine.ExecuteAsync(query, connection)));
        }

        [Fact]
        public async Task TestResultWithinLimitIsReturned()
        {
            var engine = new QueryEngine(TestModel.Model, TestModel.Mapping, dialect: SqlDialect.Sqlite, limits: new ExecutionLimits(MaxResultRows: 3));
            var query = engine.Prepare("transactions | take 3");
            await using var connection = await SqliteTestDatabase.CreateAsync();
            var result = (TableData)(await TableStream.MaterializeAsync(await engine.ExecuteAsync(query, connection)))!;
            Assert.Equal(3, result.Rows.Count);
        }

        [Fact]
        public async Task TestTooManyDatabaseRowsAreAnError()
        {
            var engine = new QueryEngine(TestModel.Model, TestModel.Mapping, dialect: SqlDialect.Sqlite, limits: new ExecutionLimits(MaxDatabaseRows: 5));
            await using var connection = await SqliteTestDatabase.CreateAsync();

            var tooMany = engine.Prepare("transactions | extend s = fuzzy(text: purpose) | summarize n = count()");
            await Assert.ThrowsAsync<QueryLimitException>(async () => await TableStream.MaterializeAsync(await engine.ExecuteAsync(tooMany, connection)));

            var fewEnough = engine.Prepare("transactions | where amount > 1000 | extend s = fuzzy(text: purpose) | summarize n = count()");
            var result = (TableData)(await TableStream.MaterializeAsync(await engine.ExecuteAsync(fewEnough, connection)))!;
            Assert.Equal(3L, result.Rows[0][0]);
        }

        [Fact]
        public async Task TestTimeoutIsAnError()
        {
            var engine = new QueryEngine(TestModel.Model, TestModel.Mapping, limits: new ExecutionLimits(Timeout: TimeSpan.FromMilliseconds(100)));
            var query = engine.Prepare("transactions | sort by amount");
            await Assert.ThrowsAsync<QueryLimitException>(async () => await TableStream.MaterializeAsync(await engine.ExecuteInMemoryAsync(query, SlowData)));
        }

        [Fact]
        public async Task TestCancellationIsNotATimeout()
        {
            var engine = new QueryEngine(TestModel.Model, TestModel.Mapping, limits: new ExecutionLimits(Timeout: TimeSpan.FromSeconds(30)));
            var query = engine.Prepare("transactions | sort by amount");
            using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
                await TableStream.MaterializeAsync(await engine.ExecuteInMemoryAsync(query, SlowData, cancellationToken: cancellation.Token), cancellation.Token));
        }

        private static TableStream SlowData(TableDefinition table) => new(table.Columns, SlowRows(TestModel.Data[table.Name]));

        private static async IAsyncEnumerable<IReadOnlyList<object?>> SlowRows(TableData data, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            foreach (var row in data.Rows)
            {
                await Task.Delay(50, cancellationToken);
                yield return row;
            }
        }
    }
}
