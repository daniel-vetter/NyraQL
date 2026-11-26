using System.Data.Common;

namespace MyKusto
{
    public sealed class QueryEngine
    {
        private readonly LanguageModel _model;
        private readonly SqlMapping _mapping;
        private readonly IReadOnlyList<Func<AnalysisContext, IEnumerable<Diagnostic>>> _analyzers;

        public QueryEngine(LanguageModel model, SqlMapping mapping, IEnumerable<Func<AnalysisContext, IEnumerable<Diagnostic>>>? analyzers = null)
        {
            _model = model;
            _mapping = mapping;
            _analyzers = analyzers?.ToList() ?? [];
        }

        public PreparedQuery Prepare(string code)
        {
            var document = Parser.Parse(code);
            var context = new AnalysisContext(document, SyntaxIndex.Build(document), _model);
            var diagnostics = SemanticAnalyzer.Analyze(context, _analyzers);
            if (diagnostics.Count > 0)
                return new PreparedQuery(context, diagnostics, null, null, "The query contains errors");

            try
            {
                var plan = QuerySplitter.Split(QueryPlanner.Build(context), PostgresEmitter.CanTranslate);
                var sql = PostgresEmitter.Emit(plan.SqlPlan, _mapping);
                return new PreparedQuery(context, diagnostics, plan, sql, null);
            }
            catch (NotSupportedException e)
            {
                return new PreparedQuery(context, diagnostics, null, null, e.Message);
            }
        }

        public async Task<object?> ExecuteAsync(PreparedQuery query, DbConnection connection, CancellationToken cancellationToken = default)
        {
            if (query.Plan == null || query.Sql == null)
                throw new InvalidOperationException(query.Error ?? "The query cannot be executed");

            var columns = query.Plan.SqlStages[^1].Columns ?? throw new InvalidOperationException("The columns of the SQL part are unknown");
            var data = await SqlReader.ReadAsync(connection, query.Sql, columns, cancellationToken);
            return InMemoryExecutor.Execute(_model, query.Plan.InMemoryStages, data);
        }

        public object? ExecuteInMemory(PreparedQuery query, Func<TableDefinition, TableData> tables)
        {
            if (query.Plan == null)
                throw new InvalidOperationException(query.Error ?? "The query cannot be executed");
            return InMemoryExecutor.Execute(_model, query.Plan.Plan.Stages, null, tables);
        }
    }
}
