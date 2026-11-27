using System.Data;
using System.Data.Common;
using System.Runtime.CompilerServices;

namespace DVetter.NyraQL
{
    /// <summary>
    /// Runs scripts in the query language: parts that only involve SQL tables run in the database, the rest in memory.
    /// Built with <see cref="Create"/>; immutable afterwards and safe to share between threads.
    /// </summary>
    public sealed class QueryEngine
    {
        private readonly LanguageModel _model;
        private readonly SqlMapping _mapping;
        private readonly SqlDialect _dialect;
        private readonly ExecutionLimits _limits;
        private readonly IReadOnlyList<Func<AnalysisContext, IEnumerable<Diagnostic>>> _analyzers;
        private readonly IReadOnlyDictionary<string, InMemoryTableSource> _memoryTables;
        private readonly IReadOnlyDictionary<FunctionDefinition, Func<SqlCall, string>> _functions;

        internal QueryEngine(
            LanguageModel model,
            SqlMapping mapping,
            IEnumerable<Func<AnalysisContext, IEnumerable<Diagnostic>>>? analyzers = null,
            SqlDialect? dialect = null,
            ExecutionLimits? limits = null)
            : this(model, mapping, analyzers, dialect ?? SqlDialect.Postgres, limits, new Dictionary<string, InMemoryTableSource>(), null)
        {
        }

        internal QueryEngine(
            LanguageModel model,
            SqlMapping mapping,
            IEnumerable<Func<AnalysisContext, IEnumerable<Diagnostic>>>? analyzers,
            SqlDialect dialect,
            ExecutionLimits? limits,
            IReadOnlyDictionary<string, InMemoryTableSource> memoryTables,
            IReadOnlyDictionary<FunctionDefinition, Func<SqlCall, string>>? functions)
        {
            _functions = functions ?? dialect.Functions;
            _model = model;
            _mapping = mapping;
            _analyzers = analyzers?.ToList() ?? [];
            _dialect = dialect;
            _limits = limits ?? new ExecutionLimits();
            _memoryTables = memoryTables;
            LanguageService = new LanguageService(model, _analyzers);
        }

        /// <summary>Starts configuring an engine for the given SQL dialect.</summary>
        /// <param name="dialect">The database dialect, such as <see cref="SqlDialect.Postgres"/> or <see cref="SqlDialect.Sqlite"/>.</param>
        /// <returns>A <see cref="QueryEngineBuilder"/> that creates the engine with <see cref="QueryEngineBuilder.Build"/>.</returns>
        /// <example>
        /// <code>
        /// var engine = QueryEngine.Create(SqlDialect.Postgres)
        ///     .AddTable("transactions", t => t
        ///         .Sql("SELECT * FROM buchungen WHERE mandant = {tenant}")
        ///         .Column("amount", DataType.Decimal, sqlName: "betrag"))
        ///     .Build();
        /// </code>
        /// </example>
        public static QueryEngineBuilder Create(SqlDialect dialect) => new(dialect);

        /// <summary>The engine's language model with all tables, functions and parameters.</summary>
        public LanguageModel Model => _model;
        /// <summary>The SQL dialect into which parts of the query are translated.</summary>
        public SqlDialect Dialect => _dialect;
        /// <summary>Editor support for this engine: error markers, completion, hover, signature help and highlighting. Needs no database.</summary>
        public LanguageService LanguageService { get; }

        /// <summary>
        /// Parses, checks and plans a script without running it. Errors in the script are returned as <see cref="PreparedQuery.Diagnostics"/>
        /// or <see cref="PreparedQuery.Error"/>, not as an exception.
        /// </summary>
        /// <param name="code">The source code of the script.</param>
        /// <returns>The prepared query; <see cref="PreparedQuery.CanExecute"/> tells whether it can be executed.</returns>
        public PreparedQuery Prepare(string code)
        {
            var document = Parser.Parse(code);
            var context = new AnalysisContext(document, SyntaxIndex.Build(document), _model);
            var diagnostics = SemanticAnalyzer.Analyze(context, _analyzers);
            if (diagnostics.Count > 0)
                return new PreparedQuery(context, diagnostics, null, null, "The query contains errors");

            try
            {
                var plan = Split(LimitResult(QueryPlanner.Build(context)));
                var sql = plan.SqlStageCount == 0 ? null : _dialect.Emit(plan.SqlPlan, _mapping, _functions);
                return new PreparedQuery(context, diagnostics, plan, sql, null);
            }
            catch (NotSupportedException e)
            {
                return new PreparedQuery(context, diagnostics, null, null, e.Message);
            }
        }

        /// <summary>
        /// Checks and runs a script and loads the complete result. Errors in the script, runtime errors and exceeded
        /// <see cref="ExecutionLimits"/> are returned as a failed <see cref="QueryResult"/>; programming errors and database errors remain exceptions.
        /// </summary>
        /// <param name="code">The source code of the script.</param>
        /// <param name="connection">The database connection. Only needed if the query reads SQL tables. A closed connection is opened and closed again afterwards.</param>
        /// <param name="parameters">The values of the parameters declared with <see cref="QueryEngineBuilder.AddParameter"/>.</param>
        /// <param name="context">The context values for placeholders such as <c>{tenant}</c> in SQL tables; they are also available in <see cref="TableSourceContext.Values"/>.</param>
        /// <param name="transaction">An active transaction that is passed to every command.</param>
        /// <param name="cancellationToken">Cancels the execution.</param>
        /// <returns>The result with the value of the last expression; tables are returned as <see cref="TableData"/>.</returns>
        /// <exception cref="InvalidOperationException">The query reads from the database, but no connection was given.</exception>
        /// <exception cref="ArgumentException">A context value required by an SQL table is missing.</exception>
        public async Task<QueryResult> RunAsync(
            string code,
            DbConnection? connection = null,
            IReadOnlyDictionary<string, object?>? parameters = null,
            IReadOnlyDictionary<string, object?>? context = null,
            DbTransaction? transaction = null,
            CancellationToken cancellationToken = default)
        {
            var query = Prepare(code);
            if (!query.CanExecute)
                return QueryResult.Failed(query.Diagnostics.Select(d => ToLanguageDiagnostic(query, d)).ToList(), query.Error);

            var opened = false;
            if (connection is { State: not ConnectionState.Open })
            {
                await connection.OpenAsync(cancellationToken);
                opened = true;
            }

            try
            {
                var value = await ExecuteAsync(query, connection, parameters, context, transaction, cancellationToken);
                return QueryResult.Succeeded(await TableStream.MaterializeAsync(value, cancellationToken));
            }
            catch (Exception e) when (e is QueryRuntimeException or QueryLimitException)
            {
                return QueryResult.Failed([], e.Message);
            }
            finally
            {
                if (opened)
                    await connection!.CloseAsync();
            }
        }

        /// <summary>
        /// Executes a query prepared with <see cref="Prepare"/>. Unlike <see cref="QueryEngine.RunAsync(string, System.Data.Common.DbConnection, System.Collections.Generic.IReadOnlyDictionary{string, object}, System.Collections.Generic.IReadOnlyDictionary{string, object}, System.Data.Common.DbTransaction, System.Threading.CancellationToken)"/>, the result is not loaded,
        /// and runtime errors as well as exceeded limits are thrown as exceptions.
        /// </summary>
        /// <param name="query">The prepared query.</param>
        /// <param name="connection">The database connection; it must already be open if the query reads SQL tables.</param>
        /// <param name="parameters">The values of the parameters declared with <see cref="QueryEngineBuilder.AddParameter"/>.</param>
        /// <param name="context">The context values for placeholders such as <c>{tenant}</c> in SQL tables.</param>
        /// <param name="transaction">An active transaction that is passed to every command.</param>
        /// <param name="cancellationToken">Cancels the execution.</param>
        /// <returns>The value of the last expression; a table as a <see cref="TableStream"/> whose rows are only produced when read.</returns>
        /// <exception cref="InvalidOperationException">The query cannot be executed, or it reads from the database but no connection was given.</exception>
        /// <exception cref="QueryRuntimeException">A runtime error in the script, such as a division by 0.</exception>
        /// <exception cref="QueryLimitException">One of the <see cref="ExecutionLimits"/> was exceeded.</exception>
        public async ValueTask<object?> ExecuteAsync(
            PreparedQuery query,
            DbConnection? connection,
            IReadOnlyDictionary<string, object?>? parameters = null,
            IReadOnlyDictionary<string, object?>? context = null,
            DbTransaction? transaction = null,
            CancellationToken cancellationToken = default)
        {
            if (query.Plan == null || !query.CanExecute)
                throw new InvalidOperationException(query.Error ?? "The query cannot be executed");

            var values = QueryParameters.Normalize(_model, parameters);
            var timeout = StartTimeout(cancellationToken);
            var database = new Database(connection, transaction, context);
            return await GuardAsync(() => RunAsync(query.Plan, query.Sql, database, values, timeout.Token), timeout, cancellationToken);
        }

        /// <summary>
        /// Executes a prepared query entirely in memory, without a database.
        /// </summary>
        /// <param name="query">The prepared query.</param>
        /// <param name="tables">Supplies the data of the SQL tables, e.g. sample data. The engine's in-memory tables are always loaded from their own source, with an empty context. Without this function, SQL tables cause an <see cref="InvalidOperationException"/>.</param>
        /// <param name="parameters">The values of the parameters declared with <see cref="QueryEngineBuilder.AddParameter"/>.</param>
        /// <param name="cancellationToken">Cancels the execution.</param>
        /// <returns>The value of the last expression; a table as a <see cref="TableStream"/>.</returns>
        /// <exception cref="InvalidOperationException">The query could not be planned.</exception>
        /// <exception cref="QueryRuntimeException">A runtime error in the script, such as a division by 0.</exception>
        /// <exception cref="QueryLimitException">One of the <see cref="ExecutionLimits"/> was exceeded.</exception>
        public async ValueTask<object?> ExecuteInMemoryAsync(PreparedQuery query, Func<TableDefinition, TableStream>? tables = null, IReadOnlyDictionary<string, object?>? parameters = null, CancellationToken cancellationToken = default)
        {
            if (query.Plan == null)
                throw new InvalidOperationException(query.Error ?? "The query cannot be executed");

            var values = QueryParameters.Normalize(_model, parameters);
            var timeout = StartTimeout(cancellationToken);
            TableStream Scan(TableDefinition table, ScanRequest request) =>
                tables != null && !_memoryTables.ContainsKey(table.Name) ? tables(table) : LoadMemoryTable(table, null, request, timeout.Token);
            return await GuardAsync(() => InMemoryExecutor.ExecuteAsync(_model, query.Plan.Plan.Stages, null, null, Scan, timeout.Token, values, null, query.Plan.Plan.Subqueries), timeout, cancellationToken);
        }

        private SplitPlan Split(QueryPlan plan) =>
            QuerySplitter.Split(plan, _functions.ContainsKey, _dialect.CanTranslate, table => !_memoryTables.ContainsKey(table.Name));

        private TableStream LoadMemoryTable(TableDefinition table, IReadOnlyDictionary<string, object?>? context, ScanRequest request, CancellationToken cancellationToken) =>
            _memoryTables.TryGetValue(table.Name, out var source)
                ? source.Load(new TableSourceContext(context ?? new Dictionary<string, object?>(), cancellationToken, request.Columns, request.Filters))
                : throw new InvalidOperationException($"Table '{table.Name}' is read from the database, but no connection was given");

        private static LanguageDiagnostic ToLanguageDiagnostic(PreparedQuery query, Diagnostic diagnostic)
        {
            var span = query.Context.Index.GetSpan(diagnostic.Node);
            return new LanguageDiagnostic(span.Start, span.Length, diagnostic.Message);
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

        private async ValueTask<object?> RunAsync(SplitPlan plan, SqlQuery? sql, Database database, IReadOnlyDictionary<string, object?> values, CancellationToken cancellationToken)
        {
            TableStream? data = null;
            if (sql != null)
            {
                var connection = database.Connection ?? throw new InvalidOperationException("This query reads from the database, but no connection was given");
                var columns = plan.SqlStages[^1].Columns ?? throw new InvalidOperationException("The columns of the SQL part are unknown");
                data = SqlReader.Read(connection, sql.Bind(values, database.Context), columns, cancellationToken, _limits.MaxDatabaseRows, _limits.Timeout, database.Transaction);
            }
            return await InMemoryExecutor.ExecuteAsync(_model, plan.InMemoryStages, data, null, (table, request) => LoadMemoryTable(table, database.Context, request, cancellationToken), cancellationToken, values,
                (subplan, token) =>
                {
                    var split = Split(subplan);
                    return RunAsync(split, split.SqlStageCount == 0 ? null : _dialect.Emit(split.SqlPlan, _mapping, _functions), database, values, token);
                },
                plan.Plan.Subqueries);
        }

        private sealed record Database(DbConnection? Connection, DbTransaction? Transaction, IReadOnlyDictionary<string, object?>? Context);
    }
}
