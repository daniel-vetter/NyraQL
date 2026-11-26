using System.Data.Common;
using System.Runtime.CompilerServices;

namespace MyKusto
{
    public sealed class QueryEngine
    {
        private readonly LanguageModel _model;
        private readonly SqlMapping _mapping;
        private readonly SqlDialect _dialect;
        private readonly ExecutionLimits _limits;
        private readonly IReadOnlyList<Func<AnalysisContext, IEnumerable<Diagnostic>>> _analyzers;

        public QueryEngine(
            LanguageModel model,
            SqlMapping mapping,
            IEnumerable<Func<AnalysisContext, IEnumerable<Diagnostic>>>? analyzers = null,
            SqlDialect? dialect = null,
            ExecutionLimits? limits = null)
        {
            _model = model;
            _mapping = mapping;
            _analyzers = analyzers?.ToList() ?? [];
            _dialect = dialect ?? SqlDialect.Postgres;
            _limits = limits ?? new ExecutionLimits();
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
                var plan = QuerySplitter.Split(LimitResult(QueryPlanner.Build(context)), _dialect);
                var sql = plan.SqlStageCount == 0 ? null : _dialect.Emit(plan.SqlPlan, _mapping);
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
            if (query.Plan == null || !query.CanExecute)
                throw new InvalidOperationException(query.Error ?? "The query cannot be executed");

            var values = QueryParameters.Normalize(_model, parameters);
            var timeout = StartTimeout(cancellationToken);
            return await GuardAsync(() => RunAsync(query.Plan, query.Sql, connection, values, context, timeout.Token), timeout, cancellationToken);
        }

        public async ValueTask<object?> ExecuteInMemoryAsync(PreparedQuery query, Func<TableDefinition, TableStream> tables, IReadOnlyDictionary<string, object?>? parameters = null, CancellationToken cancellationToken = default)
        {
            if (query.Plan == null)
                throw new InvalidOperationException(query.Error ?? "The query cannot be executed");

            var values = QueryParameters.Normalize(_model, parameters);
            var timeout = StartTimeout(cancellationToken);
            return await GuardAsync(() => InMemoryExecutor.ExecuteAsync(_model, query.Plan.Plan.Stages, null, tables, timeout.Token, values, subqueries: query.Plan.Plan.Subqueries), timeout, cancellationToken);
        }

        private QueryPlan LimitResult(QueryPlan plan)
        {
            if (_limits.MaxResultRows is not { } max || plan.Stages[^1].Columns is not { } columns)
                return plan;
            return plan with { Stages = [.. plan.Stages, new TakeStage(max + 1, columns)] };
        }

        private CancellationTokenSource StartTimeout(CancellationToken cancellationToken)
        {
            var source = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            if (_limits.Timeout is { } timeout)
                source.CancelAfter(timeout);
            return source;
        }

        private async ValueTask<object?> GuardAsync(Func<ValueTask<object?>> run, CancellationTokenSource timeout, CancellationToken cancellationToken)
        {
            object? result;
            try
            {
                result = await run();
            }
            catch (OperationCanceledException e) when (!cancellationToken.IsCancellationRequested && timeout.IsCancellationRequested)
            {
                throw TimedOut(e);
            }
            return result is TableStream stream ? stream with { Rows = GuardRows(stream.Rows, timeout, cancellationToken) } : result;
        }

        private async IAsyncEnumerable<IReadOnlyList<object?>> GuardRows(IAsyncEnumerable<IReadOnlyList<object?>> rows, CancellationTokenSource timeout, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await using var enumerator = rows.GetAsyncEnumerator(cancellationToken);
            var count = 0L;
            while (true)
            {
                try
                {
                    if (!await enumerator.MoveNextAsync())
                        yield break;
                }
                catch (OperationCanceledException e) when (!cancellationToken.IsCancellationRequested && timeout.IsCancellationRequested)
                {
                    throw TimedOut(e);
                }

                if (++count > _limits.MaxResultRows)
                    throw new QueryLimitException($"The result has more than {_limits.MaxResultRows} rows; narrow the query, e.g. with where or take");
                yield return enumerator.Current;
            }
        }

        private QueryLimitException TimedOut(Exception e) =>
            new($"The query took longer than {_limits.Timeout}; narrow the query, e.g. with where or take", e);

        private async ValueTask<object?> RunAsync(SplitPlan plan, SqlQuery? sql, DbConnection connection, IReadOnlyDictionary<string, object?> values, IReadOnlyDictionary<string, object?>? context, CancellationToken cancellationToken)
        {
            TableStream? data = null;
            if (sql != null)
            {
                var columns = plan.SqlStages[^1].Columns ?? throw new InvalidOperationException("The columns of the SQL part are unknown");
                data = SqlReader.Read(connection, sql.Bind(values, context), columns, cancellationToken, _limits.MaxDatabaseRows, _limits.Timeout);
            }
            return await InMemoryExecutor.ExecuteAsync(_model, plan.InMemoryStages, data, cancellationToken: cancellationToken, parameters: values,
                subquery: (subplan, token) =>
                {
                    var split = QuerySplitter.Split(subplan, _dialect);
                    return RunAsync(split, split.SqlStageCount == 0 ? null : _dialect.Emit(split.SqlPlan, _mapping), connection, values, context, token);
                },
                subqueries: plan.Plan.Subqueries);
        }
    }
}
