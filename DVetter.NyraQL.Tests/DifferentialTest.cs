using System.Data.Common;

namespace DVetter.NyraQL.Tests
{
    internal static class DifferentialTest
    {
        public static async Task AssertSameAsync(QueryEngine engine, PreparedQuery query, DbConnection connection, Func<TableDefinition, TableStream>? tables = null, IReadOnlyDictionary<string, object?>? parameters = null)
        {
            parameters ??= TestModel.ParameterValues;
            var inMemory = await TableStream.MaterializeAsync(await engine.ExecuteInMemoryAsync(query, tables ?? TestModel.GetData, parameters));
            var viaSql = await TableStream.MaterializeAsync(await engine.ExecuteAsync(query, connection, parameters));
            var ordered = query.Plan!.Plan.Stages.LastOrDefault(s => s is SortStage or SummarizeStage or FunctionStage) is SortStage;
            Assert.Equal(Normalize(inMemory, ordered), Normalize(viaSql, ordered));
        }

        private static string Normalize(object? result, bool ordered)
        {
            if (result is not TableData table)
                return ResultWriter.Write(result);
            var rows = ResultWriter.WriteRows(table);
            return string.Join("\n", [ResultWriter.WriteHeader(table), .. ordered ? rows : rows.Order(StringComparer.Ordinal)]);
        }
    }
}
