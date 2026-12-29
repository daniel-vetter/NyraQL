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
            LanguageService = new LanguageService(model, _analyzers, code => ToLanguageDiagnostics(Prepare(code)));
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
        /// <param name="page">A page to plan into the query, so that <see cref="PreparedQuery.Plan"/> and <see cref="PreparedQuery.Sql"/> show it. Only applies if the script returns a table.</param>
        /// <returns>The prepared query; <see cref="PreparedQuery.CanExecute"/> tells whether it can be executed.</returns>
        /// <exception cref="ArgumentException">The page is invalid or larger than <see cref="ExecutionLimits.MaxResultRows"/>.</exception>
        public PreparedQuery Prepare(string code, QueryPage? page = null)
        {
            var document = Parser.Parse(code);
            var context = new AnalysisContext(document, SyntaxIndex.Build(document), _model);
            var diagnostics = SemanticAnalyzer.Analyze(context, _analyzers);
            if (diagnostics.Count > 0)
                return new PreparedQuery(context, diagnostics, null, null, "The query contains errors");

            try
            {
                var built = QueryPlanner.Build(context);
                var returnType = GetReturnType(context, built);
                if (returnType is not TableType { Columns: not null })
                    page = null;
                var plan = Split(page == null ? LimitResult(built) : AddPage(built, page));
                var sql = plan.SqlStageCount == 0 ? null : _dialect.Emit(plan.SqlPlan, _mapping, _functions);
                return new PreparedQuery(context, diagnostics, plan, sql, null, returnType, page, FindWarnings(context, plan));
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
        /// <param name="page">The part of the result to load. Only applies if the script returns a table, see <see cref="PreparedQuery.ReturnType"/>; <see cref="QueryResult.HasMore"/> tells whether rows follow.</param>
        /// <param name="transaction">An active transaction that is passed to every command.</param>
        /// <param name="cancellationToken">Cancels the execution.</param>
        /// <returns>The result with the value of the last expression; tables are returned as <see cref="TableData"/>.</returns>
        /// <exception cref="InvalidOperationException">The query reads from the database, but no connection was given.</exception>
        /// <exception cref="ArgumentException">A context value required by an SQL table is missing, or the page is larger than <see cref="ExecutionLimits.MaxResultRows"/>.</exception>
        public async Task<QueryResult> RunAsync(
            string code,
            DbConnection? connection = null,
            IReadOnlyDictionary<string, object?>? parameters = null,
            IReadOnlyDictionary<string, object?>? context = null,
            QueryPage? page = null,
            DbTransaction? transaction = null,
            CancellationToken cancellationToken = default) =>
            await RunAsync(Prepare(code), connection, parameters, context, page, transaction, cancellationToken);

        /// <summary>
        /// Executes a query prepared with <see cref="Prepare"/>, for example one that was checked when it was saved.
        /// Runtime errors and exceeded limits are reported in the result.
        /// </summary>
        /// <param name="query">The prepared query; it must come from this engine.</param>
        /// <param name="connection">The database connection. Only needed if the query reads SQL tables. A closed connection is opened and closed again afterwards.</param>
        /// <param name="parameters">The values of the parameters declared with <see cref="QueryEngineBuilder.AddParameter"/>.</param>
        /// <param name="context">The context values for placeholders such as <c>{tenant}</c> in SQL tables; they are also available in <see cref="TableSourceContext.Values"/>.</param>
        /// <param name="page">The part of the result to load; without it, the page the query was prepared with. Only applies if the script returns a table, see <see cref="PreparedQuery.ReturnType"/>; <see cref="QueryResult.HasMore"/> tells whether rows follow.</param>
        /// <param name="transaction">An active transaction that is passed to every command.</param>
        /// <param name="cancellationToken">Cancels the execution.</param>
        /// <returns>The result with the value of the last expression; tables are returned as <see cref="TableData"/>.</returns>
        /// <exception cref="InvalidOperationException">The query reads from the database, but no connection was given.</exception>
        /// <exception cref="ArgumentException">A context value required by an SQL table is missing, or the page is larger than <see cref="ExecutionLimits.MaxResultRows"/>.</exception>
        public async Task<QueryResult> RunAsync(
            PreparedQuery query,
            DbConnection? connection = null,
            IReadOnlyDictionary<string, object?>? parameters = null,
            IReadOnlyDictionary<string, object?>? context = null,
            QueryPage? page = null,
            DbTransaction? transaction = null,
            CancellationToken cancellationToken = default)
        {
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
                page ??= query.Page;
                var warnings = ToLanguageDiagnostics(query);
                if (page == null || query.ReturnType is not TableType { Columns: not null })
                    return QueryResult.Succeeded(await TableStream.MaterializeAsync(await ExecuteAsync(query, connection, parameters, context, transaction, cancellationToken), cancellationToken), warnings);

                var paged = page == query.Page ? query.Plan! : Split(AddPage(QueryPlanner.Build(query.Context), page));
                var sql = page == query.Page ? query.Sql : paged.SqlStageCount == 0 ? null : _dialect.Emit(paged.SqlPlan, _mapping, _functions);
                var value = await TableStream.MaterializeAsync(await ExecuteAsync(paged, sql, false, connection, parameters, context, transaction, cancellationToken), cancellationToken);
                return value is TableData data && data.Rows.Count > page.Size
                    ? QueryResult.Succeeded(data with { Rows = data.Rows.Take(page.Size).ToList() }, warnings, hasMore: true)
                    : QueryResult.Succeeded(value, warnings);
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

        internal async ValueTask<object?> ExecuteAsync(
            PreparedQuery query,
            DbConnection? connection,
            IReadOnlyDictionary<string, object?>? parameters = null,
            IReadOnlyDictionary<string, object?>? context = null,
            DbTransaction? transaction = null,
            CancellationToken cancellationToken = default)
        {
            if (query.Plan == null || !query.CanExecute)
                throw new InvalidOperationException(query.Error ?? "The query cannot be executed");

            return await ExecuteAsync(query.Plan, query.Sql, true, connection, parameters, context, transaction, cancellationToken);
        }

        private async ValueTask<object?> ExecuteAsync(
            SplitPlan plan,
            SqlQuery? sql,
            bool limitRows,
            DbConnection? connection,
            IReadOnlyDictionary<string, object?>? parameters,
            IReadOnlyDictionary<string, object?>? context,
            DbTransaction? transaction,
            CancellationToken cancellationToken)
        {
            var values = QueryParameters.Normalize(_model, parameters);
            var timeout = StartTimeout(cancellationToken);
            var database = new Database(connection, transaction, context);
            return await GuardAsync(() => RunAsync(plan, sql, database, values, timeout.Token), timeout, cancellationToken, limitRows);
        }

        private QueryPlan AddPage(QueryPlan plan, QueryPage page)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(page.Offset, nameof(page));
            ArgumentOutOfRangeException.ThrowIfLessThan(page.Size, 1, nameof(page));
            if (page.Size > _limits.MaxResultRows)
                throw new ArgumentException($"The page size {page.Size} exceeds the limit of {_limits.MaxResultRows} result rows", nameof(page));
            return plan with { Stages = [.. plan.Stages, new TakeStage(page.Size + 1L, plan.Stages[^1].Columns, page.Offset)] };
        }

        private static DataType? GetReturnType(AnalysisContext context, QueryPlan plan) => plan.Stages[^1] switch
        {
            FunctionStage function => function.OutputType,
            EvaluateStage evaluate => Types.GetDataType(context, evaluate.Expression),
            { Columns: { } columns } => DataType.Table(columns),
            _ => null,
        };

        internal async ValueTask<object?> ExecuteInMemoryAsync(PreparedQuery query, Func<TableDefinition, TableStream>? tables = null, IReadOnlyDictionary<string, object?>? parameters = null, CancellationToken cancellationToken = default)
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

        private IReadOnlyList<Diagnostic> FindWarnings(AnalysisContext context, SplitPlan plan) =>
            QuerySplitter.FindUnboundedReads(plan, _functions.ContainsKey, _dialect.CanTranslate, table => !_memoryTables.ContainsKey(table.Name))
                .Select(read => new Diagnostic(Locate(context, read.Cause), Describe(read)))
                .Distinct()
                .ToList();

        private static SyntaxNode Locate(AnalysisContext context, SyntaxNode? cause)
        {
            return (cause is FunctionCallExpressionNode call ? Find(call.Name) : null) ?? (cause == null ? null : Find(cause)) ?? context.Document.Expression;

            SyntaxNode? Find(SyntaxNode node) =>
                context.Index.TryGetSpan(node, out _) ? node : node.GetChildren().Select(Find).FirstOrDefault(n => n != null);
        }

        private static string Describe(UnboundedRead read)
        {
            var step = read.Cause switch
            {
                FunctionCallExpressionNode call => $"'{call.Name.Text}'",
                JoinOperatorNode => "This join",
                UnionOperatorNode => "This union",
                _ => "This step",
            };
            return $"{step} does not run in the database, so the query continues in memory and reads all rows of '{read.Table.Name}'. Narrow them first with a 'where' or 'take' that the database can run.";
        }

        private static IReadOnlyList<LanguageDiagnostic> ToLanguageDiagnostics(PreparedQuery query) =>
            query.Warnings.Select(w => ToLanguageDiagnostic(query, w)).ToList();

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

        private async ValueTask<object?> GuardAsync(Func<ValueTask<object?>> run, CancellationTokenSource timeout, CancellationToken cancellationToken, bool limitRows = true)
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
            return result is TableStream stream ? stream with { Rows = GuardRows(stream.Rows, timeout, limitRows, cancellationToken) } : result;
        }

        private async IAsyncEnumerable<IReadOnlyList<object?>> GuardRows(IAsyncEnumerable<IReadOnlyList<object?>> rows, CancellationTokenSource timeout, bool limitRows, [EnumeratorCancellation] CancellationToken cancellationToken = default)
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

                if (limitRows && ++count > _limits.MaxResultRows)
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
