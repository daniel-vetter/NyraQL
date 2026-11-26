using System.Collections.Frozen;

namespace MyKusto
{
    /// <summary>
    /// Konfiguriert eine <see cref="QueryEngine"/>: Tabellen, Funktionen, Parameter, Analyzer und Grenzen. Entsteht mit
    /// <see cref="QueryEngine.Create"/>. Nicht threadsicher; spätere Änderungen wirken nicht auf bereits gebaute Engines.
    /// </summary>
    /// <example>
    /// <code>
    /// var engine = QueryEngine.Create(SqlDialect.Postgres)
    ///     .AddTable("users", t => t
    ///         .Sql("SELECT * FROM benutzer")
    ///         .Column("name", DataType.String))
    ///     .AddFunction("net", f => f
    ///         .Parameter("value", DataType.Decimal)
    ///         .Returns(DataType.Decimal)
    ///         .Implementation(i => i.Get&lt;decimal?&gt;("value") / 1.19m)
    ///         .Sql("({value} / 1.19)"))
    ///     .AddParameter("since", DataType.DateTime, "Beginn des Zeitraums")
    ///     .WithLimits(new ExecutionLimits(MaxResultRows: 10_000, Timeout: TimeSpan.FromSeconds(30)))
    ///     .Build();
    /// </code>
    /// </example>
    public sealed class QueryEngineBuilder
    {
        private readonly SqlDialect _dialect;
        private readonly List<(TableDefinition Table, TableSource Source)> _tables = [];
        private readonly List<FunctionDefinition> _functions = [];
        private readonly List<FunctionDefinition> _replacements = [];
        private readonly Dictionary<string, Func<SqlCall, string>> _translations = [];
        private readonly List<QueryParameterDefinition> _parameters = [];
        private readonly List<Func<AnalysisContext, IEnumerable<Diagnostic>>> _analyzers = [];
        private ExecutionLimits? _limits;

        internal QueryEngineBuilder(SqlDialect dialect)
        {
            _dialect = dialect;
        }

        /// <summary>Fügt eine fertige Tabellenquelle hinzu, etwa eine <see cref="SqlTableSource"/> oder <see cref="InMemoryTableSource"/>, die mehrere Engines teilen.</summary>
        /// <exception cref="ArgumentException">Eine Tabelle mit diesem Namen ist bereits definiert.</exception>
        public QueryEngineBuilder AddTable(TableSource source)
        {
            if (_tables.Any(t => t.Table.Name == source.Name))
                throw new ArgumentException($"Table '{source.Name}' is already defined", nameof(source));
            if (source is SqlTableSource sql)
                sql.ToMapping();
            _tables.Add((new TableDefinition(source.Name, source.Schema.ToList()), source));
            return this;
        }

        /// <summary>Legt eine Tabelle mit einem Builder an. Die erste Methode wählt die Quelle (<see cref="ITableBuilder.Sql"/>, <see cref="ITableBuilder.Load"/> oder <see cref="ITableBuilder.Data"/>), danach folgen die Spalten.</summary>
        /// <param name="name">Der Name der Tabelle in der Sprache.</param>
        /// <param name="configure">Konfiguriert die Tabelle und gibt den Builder des letzten Schritts zurück.</param>
        /// <exception cref="ArgumentException">Die Tabelle hat keine Quelle oder keine Spalte, eine Spalte ist doppelt, oder der Name ist bereits vergeben.</exception>
        public QueryEngineBuilder AddTable(string name, Func<ITableBuilder, ITable> configure)
        {
            var table = new TableBuilder(name);
            return AddTable(table.Build(configure(table)));
        }

        /// <summary>Legt eine eigene Funktion mit einem <see cref="FunctionBuilder"/> an. Pflicht sind <see cref="FunctionBuilder.Returns(DataType)"/> und <see cref="FunctionBuilder.Implementation(Func{FunctionInvocation, object})"/>.</summary>
        /// <param name="name">Der Name der Funktion in der Sprache.</param>
        /// <param name="configure">Beschreibt die Funktion.</param>
        /// <exception cref="ArgumentException">Rückgabetyp oder Implementierung fehlen, die SQL-Vorlage passt nicht zu den Parametern, oder der Name ist bereits vergeben.</exception>
        public QueryEngineBuilder AddFunction(string name, Action<FunctionBuilder> configure)
        {
            var function = new FunctionBuilder(new FunctionDefinition { Name = name });
            configure(function);
            return AddFunction(function.Build());
        }

        /// <summary>
        /// Ersetzt eine eingebaute Funktion. Der <see cref="FunctionBuilder"/> startet mit der eingebauten Definition, ihrer Implementierung
        /// und ihrer SQL-Übersetzung; geändert wird nur, was konfiguriert wird.
        /// </summary>
        /// <param name="name">Der Name der eingebauten Funktion.</param>
        /// <param name="configure">Ändert die Funktion.</param>
        /// <exception cref="ArgumentException">Es gibt keine eingebaute Funktion dieses Namens, oder sie wurde bereits ersetzt.</exception>
        public QueryEngineBuilder ReplaceFunction(string name, Action<FunctionBuilder> configure)
        {
            var builtin = BuiltinFunctions.All.FirstOrDefault(f => f.Name == name)
                ?? throw new ArgumentException($"'{name}' is not a built-in function; add it with AddFunction", nameof(name));
            var inherited = _dialect.Functions.TryGetValue(builtin, out var translate) ? SqlTranslation.Code(translate) : null;
            var function = new FunctionBuilder(builtin with { Sql = inherited }, inheritedSql: inherited != null);
            configure(function);
            return ReplaceFunction(function.Build());
        }

        /// <summary>Fügt eine fertige Funktionsdefinition hinzu, etwa eine, die mehrere Engines teilen.</summary>
        /// <exception cref="ArgumentException">Eine Funktion mit diesem Namen ist bereits definiert, oder die SQL-Vorlage passt nicht zu den Parametern.</exception>
        public QueryEngineBuilder AddFunction(FunctionDefinition function)
        {
            EnsureNew(function);
            _functions.Add(function);
            SetTranslation(function);
            return this;
        }

        /// <summary>Ersetzt die eingebaute Funktion gleichen Namens durch eine fertige Definition.</summary>
        /// <exception cref="ArgumentException">Eine Funktion mit diesem Namen ist bereits definiert oder ersetzt, oder die SQL-Vorlage passt nicht zu den Parametern.</exception>
        public QueryEngineBuilder ReplaceFunction(FunctionDefinition function)
        {
            EnsureNew(function);
            _replacements.Add(function);
            SetTranslation(function);
            return this;
        }

        private void EnsureNew(FunctionDefinition function)
        {
            if (_functions.Concat(_replacements).Any(f => f.Name == function.Name))
                throw new ArgumentException($"Function '{function.Name}' is already defined", nameof(function));
        }

        private void SetTranslation(FunctionDefinition function)
        {
            if (function.Sql != null)
                _translations[function.Name] = function.Sql.Compile(function);
        }

        /// <summary>Legt einen Parameter an, den Skripte als <c>@name</c> verwenden und dessen Wert beim Ausführen übergeben wird.</summary>
        /// <param name="name">Der Name ohne <c>@</c>.</param>
        /// <param name="type">Der Typ des Werts.</param>
        /// <param name="description">Text für Hover und Vervollständigung.</param>
        public QueryEngineBuilder AddParameter(string name, ScalarType type, string? description = null)
        {
            _parameters.Add(new QueryParameterDefinition(name, type, description));
            return this;
        }

        /// <summary>Fügt eine eigene Prüfung hinzu. Ihre Meldungen erscheinen im Editor und verhindern die Ausführung.</summary>
        /// <param name="analyzer">Liefert zum geprüften Skript die gefundenen Fehler.</param>
        public QueryEngineBuilder AddAnalyzer(Func<AnalysisContext, IEnumerable<Diagnostic>> analyzer)
        {
            _analyzers.Add(analyzer);
            return this;
        }

        /// <summary>Setzt die Grenzen für jede Ausführung: Ergebniszeilen, gelesene Datenbankzeilen und Laufzeit.</summary>
        public QueryEngineBuilder WithLimits(ExecutionLimits limits)
        {
            _limits = limits;
            return this;
        }

        /// <summary>Erzeugt die unveränderliche <see cref="QueryEngine"/>.</summary>
        /// <exception cref="ArgumentException">Die Abbildung der SQL-Tabellen ist ungültig, etwa eine Spalte mit <see cref="DateTimeStorage.LocalTime"/> ohne Zeitzone.</exception>
        public QueryEngine Build()
        {
            var model = new LanguageModel(_tables.Select(t => t.Table), _functions, _parameters, _replacements);
            var functions = new Dictionary<FunctionDefinition, Func<SqlCall, string>>(ReferenceEqualityComparer.Instance);
            foreach (var (function, translate) in _dialect.Functions)
            {
                if (_replacements.All(r => r.Name != function.Name))
                    functions[function] = translate;
            }
            foreach (var (name, translate) in _translations)
                functions[model.FindFunction(name)!] = translate;
            var sqlTables = _tables.Where(t => t.Source is SqlTableSource).ToList();
            var mapping = new SqlMapping(sqlTables.Select(t => ((SqlTableSource)t.Source).ToMapping()));
            var problems = mapping.Validate(new LanguageModel(sqlTables.Select(t => t.Table), [])).ToList();
            if (problems.Count > 0)
                throw new ArgumentException(string.Join("\n", problems));

            var memoryTables = _tables
                .Where(t => t.Source is InMemoryTableSource)
                .ToDictionary(t => t.Table.Name, t => (InMemoryTableSource)t.Source);
            return new QueryEngine(model, mapping, _analyzers.ToList(), _dialect, _limits, memoryTables, functions.ToFrozenDictionary(ReferenceEqualityComparer.Instance));
        }
    }
}
