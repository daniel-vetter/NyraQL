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

        public async ValueTask<object?> ExecuteAsync(PreparedQuery query, DbConnection connection, IReadOnlyDictionary<string, object?>? parameters = null, CancellationToken cancellationToken = default)
        {
            if (query.Plan == null || query.Sql == null)
                throw new InvalidOperationException(query.Error ?? "The query cannot be executed");

            var values = QueryParameters.Normalize(_model, parameters);
            var columns = query.Plan.SqlStages[^1].Columns ?? throw new InvalidOperationException("The columns of the SQL part are unknown");
            var data = SqlReader.Read(connection, query.Sql.Bind(values), columns, cancellationToken);
            return await InMemoryExecutor.ExecuteAsync(_model, query.Plan.InMemoryStages, data, cancellationToken: cancellationToken, parameters: values);
        }

        public async ValueTask<object?> ExecuteInMemoryAsync(PreparedQuery query, Func<TableDefinition, TableStream> tables, IReadOnlyDictionary<string, object?>? parameters = null, CancellationToken cancellationToken = default)
        {
            if (query.Plan == null)
                throw new InvalidOperationException(query.Error ?? "The query cannot be executed");
            return await InMemoryExecutor.ExecuteAsync(_model, query.Plan.Plan.Stages, null, tables, cancellationToken, QueryParameters.Normalize(_model, parameters));
        }
    }
}
