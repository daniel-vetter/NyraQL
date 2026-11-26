using System.Data.Common;

namespace MyKusto
{
    public sealed class QueryEngine
    {
        private readonly LanguageModel _model;
        private readonly SqlMapping _mapping;
        private readonly SqlDialect _dialect;
        private readonly IReadOnlyList<Func<AnalysisContext, IEnumerable<Diagnostic>>> _analyzers;

        public QueryEngine(LanguageModel model, SqlMapping mapping, IEnumerable<Func<AnalysisContext, IEnumerable<Diagnostic>>>? analyzers = null, SqlDialect? dialect = null)
        {
            _model = model;
            _mapping = mapping;
            _analyzers = analyzers?.ToList() ?? [];
            _dialect = dialect ?? SqlDialect.Postgres;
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
                var plan = QuerySplitter.Split(QueryPlanner.Build(context), _dialect);
                var sql = _dialect.Emit(plan.SqlPlan, _mapping);
                return new PreparedQuery(context, diagnostics, plan, sql, null);
            }
            catch (NotSupportedException e)
            {
                return new PreparedQuery(context, diagnostics, null, null, e.Message);
            }
        }

        public async ValueTask<object?> ExecuteAsync(
            PreparedQuery query,
            DbConnection connection,
            IReadOnlyDictionary<string, object?>? parameters = null,
            IReadOnlyDictionary<string, object?>? context = null,
            CancellationToken cancellationToken = default)
        {
            if (query.Plan == null || query.Sql == null)
                throw new InvalidOperationException(query.Error ?? "The query cannot be executed");

            var values = QueryParameters.Normalize(_model, parameters);
            return await RunAsync(query.Plan, query.Sql, connection, values, context, cancellationToken);
        }

        private async ValueTask<object?> RunAsync(SplitPlan plan, SqlQuery sql, DbConnection connection, IReadOnlyDictionary<string, object?> values, IReadOnlyDictionary<string, object?>? context, CancellationToken cancellationToken)
        {
            var columns = plan.SqlStages[^1].Columns ?? throw new InvalidOperationException("The columns of the SQL part are unknown");
            var data = SqlReader.Read(connection, sql.Bind(values, context), columns, cancellationToken);
            return await InMemoryExecutor.ExecuteAsync(_model, plan.InMemoryStages, data, cancellationToken: cancellationToken, parameters: values,
                subquery: (subplan, token) =>
                {
                    var split = QuerySplitter.Split(subplan, _dialect);
                    return RunAsync(split, _dialect.Emit(split.SqlPlan, _mapping), connection, values, context, token);
                });
        }

        public async ValueTask<object?> ExecuteInMemoryAsync(PreparedQuery query, Func<TableDefinition, TableStream> tables, IReadOnlyDictionary<string, object?>? parameters = null, CancellationToken cancellationToken = default)
        {
            if (query.Plan == null)
                throw new InvalidOperationException(query.Error ?? "The query cannot be executed");
            return await InMemoryExecutor.ExecuteAsync(_model, query.Plan.Plan.Stages, null, tables, cancellationToken, QueryParameters.Normalize(_model, parameters));
        }
    }
}
