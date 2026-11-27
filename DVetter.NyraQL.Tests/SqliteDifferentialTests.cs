using Microsoft.Data.Sqlite;

namespace DVetter.NyraQL.Tests
{
    public class SqliteDifferentialTests
    {
        private static readonly QueryEngine Engine = new(TestModel.Model, TestModel.Mapping, dialect: SqlDialect.Sqlite);

        private static readonly QueryEngine AsciiEngine = new(TestModel.Model, TestModel.Mapping, dialect: new SqliteDialect(asciiCaseFolding: true));
        public static IEnumerable<object[]> Cases() => DataDrivenTest.Cases("ExecutionTests");

        [Theory]
        [MemberData(nameof(Cases))]
        public async Task SqlMatchesInMemory(string name)
        {
            var query = Engine.Prepare(DataDrivenTest.ReadCode("ExecutionTests", name));
            Assert.True(query.CanExecute, query.Error);

            await using var connection = await SqliteTestDatabase.CreateAsync();
            await DifferentialTest.AssertSameAsync(Engine, query, connection, GetStoredData);
        }

        [Theory]
        [MemberData(nameof(Cases))]
        public async Task SqlMatchesInMemoryWithAsciiCaseFolding(string name)
        {
            var query = AsciiEngine.Prepare(DataDrivenTest.ReadCode("ExecutionTests", name));
            Assert.True(query.CanExecute, query.Error);

            await using var connection = await SqliteTestDatabase.CreateAsync();
            await DifferentialTest.AssertSameAsync(AsciiEngine, query, connection, GetStoredData);
        }

        [Fact]
        public async Task TestDivisionByZeroIsAnError()
        {
            var query = Engine.Prepare("transactions | extend x = amount / 0");
            await using var connection = await SqliteTestDatabase.CreateAsync();
            await Assert.ThrowsAsync<SqliteException>(async () => await TableStream.MaterializeAsync(await Engine.ExecuteAsync(query, connection)));
        }

        private static TableStream GetStoredData(TableDefinition table)
        {
            var data = TestModel.Data[table.Name];
            var rows = data.Rows
                .Select(row => (IReadOnlyList<object?>)row.Select((value, i) => SqlReader.Normalize(SqlDialect.Sqlite.ConvertValue(value), data.Columns[i].Type)).ToArray())
                .ToList();
            return new TableData(data.Columns, rows).ToStream();
        }
    }
}
