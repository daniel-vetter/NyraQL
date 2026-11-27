using System.Collections.Frozen;

namespace DVetter.NyraQL
{
    /// <summary>
    /// Configures a <see cref="QueryEngine"/>: tables, functions, parameters, analyzers and limits. Created with
    /// <see cref="QueryEngine.Create"/>. Not thread-safe; later changes do not affect engines that were already built.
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
    ///     .AddParameter("since", DataType.DateTime, "Start of the period")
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

        /// <summary>Adds a ready-made table source, such as a <see cref="SqlTableSource"/> or <see cref="InMemoryTableSource"/> shared by several engines.</summary>
        /// <exception cref="ArgumentException">A table with this name is already defined.</exception>
        public QueryEngineBuilder AddTable(TableSource source)
        {
            if (_tables.Any(t => t.Table.Name == source.Name))
                throw new ArgumentException($"Table '{source.Name}' is already defined", nameof(source));
            if (source is SqlTableSource sql)
                sql.ToMapping();
            _tables.Add((new TableDefinition(source.Name, source.Schema.ToList()), source));
            return this;
        }

        /// <summary>Defines a table with a builder. The first method chooses the source (<see cref="ITableBuilder.Sql"/>, <see cref="ITableBuilder.Load"/> or <see cref="ITableBuilder.Data"/>); the columns follow.</summary>
        /// <param name="name">The name of the table in the language.</param>
        /// <param name="configure">Configures the table and returns the builder of the last step.</param>
        /// <exception cref="ArgumentException">The table has no source or no column, a column is duplicated, or the name is already taken.</exception>
        public QueryEngineBuilder AddTable(string name, Func<ITableBuilder, ITable> configure)
        {
            var table = new TableBuilder(name);
            return AddTable(table.Build(configure(table)));
        }

        /// <summary>Defines a custom function with a <see cref="FunctionBuilder"/>. <see cref="FunctionBuilder.Returns(DataType)"/> and <see cref="FunctionBuilder.Implementation(Func{FunctionInvocation, object})"/> are required.</summary>
        /// <param name="name">The name of the function in the language.</param>
        /// <param name="configure">Describes the function.</param>
        /// <exception cref="ArgumentException">The return type or implementation is missing, the SQL template does not match the parameters, or the name is already taken.</exception>
        public QueryEngineBuilder AddFunction(string name, Action<FunctionBuilder> configure)
        {
            var function = new FunctionBuilder(new FunctionDefinition { Name = name });
            configure(function);
            return AddFunction(function.Build());
        }

        /// <summary>
        /// Replaces a built-in function. The <see cref="FunctionBuilder"/> starts with the built-in definition, its implementation
        /// and its SQL translation; only what is configured changes.
        /// </summary>
        /// <param name="name">The name of the built-in function.</param>
        /// <param name="configure">Modifies the function.</param>
        /// <exception cref="ArgumentException">There is no built-in function with this name, or it was already replaced.</exception>
        public QueryEngineBuilder ReplaceFunction(string name, Action<FunctionBuilder> configure)
        {
            var builtin = BuiltinFunctions.All.FirstOrDefault(f => f.Name == name)
                ?? throw new ArgumentException($"'{name}' is not a built-in function; add it with AddFunction", nameof(name));
            var inherited = _dialect.Functions.TryGetValue(builtin, out var translate) ? SqlTranslation.Code(translate) : null;
            var function = new FunctionBuilder(builtin with { Sql = inherited }, inheritedSql: inherited != null);
            configure(function);
            return ReplaceFunction(function.Build());
        }

        /// <summary>Adds a ready-made function definition, such as one shared by several engines.</summary>
        /// <exception cref="ArgumentException">A function with this name is already defined, or the SQL template does not match the parameters.</exception>
        public QueryEngineBuilder AddFunction(FunctionDefinition function)
        {
            EnsureNew(function);
            _functions.Add(function);
            SetTranslation(function);
            return this;
        }

        /// <summary>Replaces the built-in function of the same name with a ready-made definition.</summary>
        /// <exception cref="ArgumentException">A function with this name is already defined or replaced, or the SQL template does not match the parameters.</exception>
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

        /// <summary>Declares a parameter that scripts use as <c>@name</c> and whose value is passed at execution time.</summary>
        /// <param name="name">The name without <c>@</c>.</param>
        /// <param name="type">The type of the value.</param>
        /// <param name="description">Text for hover and completion.</param>
        public QueryEngineBuilder AddParameter(string name, ScalarType type, string? description = null)
        {
            _parameters.Add(new QueryParameterDefinition(name, type, description));
            return this;
        }

        /// <summary>Adds a custom check. Its messages appear in the editor and prevent execution.</summary>
        /// <param name="analyzer">Returns the errors found in the checked script.</param>
        public QueryEngineBuilder AddAnalyzer(Func<AnalysisContext, IEnumerable<Diagnostic>> analyzer)
        {
            _analyzers.Add(analyzer);
            return this;
        }

        /// <summary>Sets the limits for every execution: result rows, database rows read and run time.</summary>
        public QueryEngineBuilder WithLimits(ExecutionLimits limits)
        {
            _limits = limits;
            return this;
        }

        /// <summary>Creates the immutable <see cref="QueryEngine"/>.</summary>
        /// <exception cref="ArgumentException">The mapping of the SQL tables is invalid, such as a column with <see cref="DateTimeStorage.LocalTime"/> without a time zone.</exception>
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
