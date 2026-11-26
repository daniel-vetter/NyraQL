using System.Data;
using System.Data.Common;
using System.Runtime.CompilerServices;

namespace MyKusto
{
    /// <summary>
    /// Führt Skripte in der Abfragesprache aus: Teile, die nur SQL-Tabellen betreffen, laufen in der Datenbank, der Rest im Speicher.
    /// Wird mit <see cref="Create"/> gebaut, ist danach unveränderlich und lässt sich gefahrlos zwischen Threads teilen.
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

        /// <summary>Startet die Konfiguration einer Engine für den angegebenen SQL-Dialekt.</summary>
        /// <param name="dialect">Der Dialekt der Datenbank, etwa <see cref="SqlDialect.Postgres"/> oder <see cref="SqlDialect.Sqlite"/>.</param>
        /// <returns>Ein <see cref="QueryEngineBuilder"/>, der mit <see cref="QueryEngineBuilder.Build"/> die Engine erzeugt.</returns>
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

        /// <summary>Das Sprachmodell der Engine mit allen Tabellen, Funktionen und Parametern.</summary>
        public LanguageModel Model => _model;
        /// <summary>Der SQL-Dialekt, in den Teile der Abfrage übersetzt werden.</summary>
        public SqlDialect Dialect => _dialect;
        /// <summary>Editor-Unterstützung für diese Engine: Fehlermarkierungen, Vervollständigung, Hover, Signaturhilfe und Hervorhebung. Braucht keine Datenbank.</summary>
        public LanguageService LanguageService { get; }

        /// <summary>
        /// Parst, prüft und plant ein Skript, ohne es auszuführen. Fehler im Skript kommen als <see cref="PreparedQuery.Diagnostics"/>
        /// bzw. <see cref="PreparedQuery.Error"/> zurück, nicht als Ausnahme.
        /// </summary>
        /// <param name="code">Der Quelltext des Skripts.</param>
        /// <returns>Die vorbereitete Abfrage; ob sie ausführbar ist, sagt <see cref="PreparedQuery.CanExecute"/>.</returns>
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
        /// Prüft und führt ein Skript aus und lädt das Ergebnis vollständig. Fehler im Skript, Laufzeitfehler und überschrittene
        /// <see cref="ExecutionLimits"/> kommen als fehlgeschlagenes <see cref="QueryResult"/> zurück; Programmfehler und Fehler der Datenbank bleiben Ausnahmen.
        /// </summary>
        /// <param name="code">Der Quelltext des Skripts.</param>
        /// <param name="connection">Die Datenbankverbindung. Nur nötig, wenn die Abfrage SQL-Tabellen liest. Eine geschlossene Verbindung wird geöffnet und danach wieder geschlossen.</param>
        /// <param name="parameters">Die Werte der mit <see cref="QueryEngineBuilder.AddParameter"/> angelegten Parameter.</param>
        /// <param name="context">Die Kontextwerte für Platzhalter wie <c>{tenant}</c> in SQL-Tabellen; sie stehen auch in <see cref="TableSourceContext.Values"/>.</param>
        /// <param name="transaction">Eine laufende Transaktion, die an jeden Befehl weitergegeben wird.</param>
        /// <param name="cancellationToken">Bricht die Ausführung ab.</param>
        /// <returns>Das Ergebnis mit dem Wert des letzten Ausdrucks; Tabellen kommen als <see cref="TableData"/>.</returns>
        /// <exception cref="InvalidOperationException">Die Abfrage liest aus der Datenbank, aber es wurde keine Verbindung übergeben.</exception>
        /// <exception cref="ArgumentException">Ein Kontextwert, den eine SQL-Tabelle braucht, fehlt.</exception>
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
        /// Führt eine mit <see cref="Prepare"/> vorbereitete Abfrage aus. Anders als <see cref="QueryEngine.RunAsync(string, System.Data.Common.DbConnection, System.Collections.Generic.IReadOnlyDictionary{string, object}, System.Collections.Generic.IReadOnlyDictionary{string, object}, System.Data.Common.DbTransaction, System.Threading.CancellationToken)"/> wird das Ergebnis nicht geladen,
        /// und Laufzeitfehler sowie überschrittene Grenzen kommen als Ausnahme.
        /// </summary>
        /// <param name="query">Die vorbereitete Abfrage.</param>
        /// <param name="connection">Die Datenbankverbindung; sie muss bereits geöffnet sein, wenn die Abfrage SQL-Tabellen liest.</param>
        /// <param name="parameters">Die Werte der mit <see cref="QueryEngineBuilder.AddParameter"/> angelegten Parameter.</param>
        /// <param name="context">Die Kontextwerte für Platzhalter wie <c>{tenant}</c> in SQL-Tabellen.</param>
        /// <param name="transaction">Eine laufende Transaktion, die an jeden Befehl weitergegeben wird.</param>
        /// <param name="cancellationToken">Bricht die Ausführung ab.</param>
        /// <returns>Der Wert des letzten Ausdrucks; eine Tabelle als <see cref="TableStream"/>, deren Zeilen erst beim Lesen ermittelt werden.</returns>
        /// <exception cref="InvalidOperationException">Die Abfrage ist nicht ausführbar, oder sie liest aus der Datenbank, aber es wurde keine Verbindung übergeben.</exception>
        /// <exception cref="QueryRuntimeException">Ein Laufzeitfehler im Skript, etwa eine Division durch 0.</exception>
        /// <exception cref="QueryLimitException">Eine der <see cref="ExecutionLimits"/> wurde überschritten.</exception>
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
        /// Führt eine vorbereitete Abfrage vollständig im Speicher aus, ohne Datenbank.
        /// </summary>
        /// <param name="query">Die vorbereitete Abfrage.</param>
        /// <param name="tables">Liefert die Daten einer Tabelle. Ohne Angabe werden die Speicher-Tabellen der Engine mit leerem Kontext geladen; SQL-Tabellen führen dann zu einer <see cref="InvalidOperationException"/>.</param>
        /// <param name="parameters">Die Werte der mit <see cref="QueryEngineBuilder.AddParameter"/> angelegten Parameter.</param>
        /// <param name="cancellationToken">Bricht die Ausführung ab.</param>
        /// <returns>Der Wert des letzten Ausdrucks; eine Tabelle als <see cref="TableStream"/>.</returns>
        /// <exception cref="InvalidOperationException">Die Abfrage konnte nicht geplant werden.</exception>
        /// <exception cref="QueryRuntimeException">Ein Laufzeitfehler im Skript, etwa eine Division durch 0.</exception>
        /// <exception cref="QueryLimitException">Eine der <see cref="ExecutionLimits"/> wurde überschritten.</exception>
        public async ValueTask<object?> ExecuteInMemoryAsync(PreparedQuery query, Func<TableDefinition, TableStream>? tables = null, IReadOnlyDictionary<string, object?>? parameters = null, CancellationToken cancellationToken = default)
        {
            if (query.Plan == null)
                throw new InvalidOperationException(query.Error ?? "The query cannot be executed");

            var values = QueryParameters.Normalize(_model, parameters);
            var timeout = StartTimeout(cancellationToken);
            var load = tables ?? (table => LoadMemoryTable(table, null, timeout.Token));
            return await GuardAsync(() => InMemoryExecutor.ExecuteAsync(_model, query.Plan.Plan.Stages, null, load, timeout.Token, values, subqueries: query.Plan.Plan.Subqueries), timeout, cancellationToken);
        }

        private SplitPlan Split(QueryPlan plan) =>
            QuerySplitter.Split(plan, _functions.ContainsKey, _dialect.CanTranslate, table => !_memoryTables.ContainsKey(table.Name));

        private TableStream LoadMemoryTable(TableDefinition table, IReadOnlyDictionary<string, object?>? context, CancellationToken cancellationToken) =>
            _memoryTables.TryGetValue(table.Name, out var source)
                ? source.Load(new TableSourceContext(context ?? new Dictionary<string, object?>(), cancellationToken))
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
            return await InMemoryExecutor.ExecuteAsync(_model, plan.InMemoryStages, data, table => LoadMemoryTable(table, database.Context, cancellationToken), cancellationToken, values,
                subquery: (subplan, token) =>
                {
                    var split = Split(subplan);
                    return RunAsync(split, split.SqlStageCount == 0 ? null : _dialect.Emit(split.SqlPlan, _mapping, _functions), database, values, token);
                },
                subqueries: plan.Plan.Subqueries);
        }

        private sealed record Database(DbConnection? Connection, DbTransaction? Transaction, IReadOnlyDictionary<string, object?>? Context);
    }
}
