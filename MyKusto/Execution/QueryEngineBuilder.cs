using System.Collections.Frozen;

namespace MyKusto
{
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
        private bool _requireContext;

        internal QueryEngineBuilder(SqlDialect dialect)
        {
            _dialect = dialect;
        }

        public QueryEngineBuilder AddTable(string name, IReadOnlyList<ColumnDefinition> columns, TableSource source)
        {
            if (_tables.Any(t => t.Table.Name == name))
                throw new ArgumentException($"Table '{name}' is already defined", nameof(name));
            _tables.Add((new TableDefinition(name, columns.ToList()), source));
            return this;
        }

        public QueryEngineBuilder AddFunction(FunctionDefinition function, string? sql = null) =>
            AddFunction(function, sql == null ? null : Template(function, sql));

        public QueryEngineBuilder AddFunction(FunctionDefinition function, Func<SqlCall, string>? sql)
        {
            if (_functions.Concat(_replacements).Any(f => f.Name == function.Name))
                throw new ArgumentException($"Function '{function.Name}' is already defined", nameof(function));
            _functions.Add(function);
            SetTranslation(function, sql);
            return this;
        }

        public QueryEngineBuilder ReplaceFunction(FunctionDefinition function, string? sql = null) =>
            ReplaceFunction(function, sql == null ? null : Template(function, sql));

        public QueryEngineBuilder ReplaceFunction(FunctionDefinition function, Func<SqlCall, string>? sql)
        {
            if (_functions.Concat(_replacements).Any(f => f.Name == function.Name))
                throw new ArgumentException($"Function '{function.Name}' is already defined", nameof(function));
            _replacements.Add(function);
            SetTranslation(function, sql);
            return this;
        }

        private static Func<SqlCall, string> Template(FunctionDefinition function, string sql)
        {
            SqlTemplate.ValidateTranslation(sql, function);
            return SqlTemplate.Translation(sql);
        }

        private void SetTranslation(FunctionDefinition function, Func<SqlCall, string>? sql)
        {
            if (sql != null)
                _translations[function.Name] = sql;
        }

        public QueryEngineBuilder AddParameter(string name, ScalarType type, string? description = null)
        {
            _parameters.Add(new QueryParameterDefinition(name, type, description));
            return this;
        }

        public QueryEngineBuilder AddAnalyzer(Func<AnalysisContext, IEnumerable<Diagnostic>> analyzer)
        {
            _analyzers.Add(analyzer);
            return this;
        }

        public QueryEngineBuilder WithLimits(ExecutionLimits limits)
        {
            _limits = limits;
            return this;
        }

        public QueryEngineBuilder RequireContext()
        {
            _requireContext = true;
            return this;
        }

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
            var mapping = new SqlMapping(sqlTables.Select(t => ((SqlTableSource)t.Source).ToMapping(t.Table.Name, t.Table.Columns)));
            var problems = mapping.Validate(new LanguageModel(sqlTables.Select(t => t.Table), []), _requireContext).ToList();
            if (problems.Count > 0)
                throw new ArgumentException(string.Join("\n", problems));

            var memoryTables = _tables
                .Where(t => t.Source is InMemoryTableSource)
                .ToDictionary(t => t.Table.Name, t => (InMemoryTableSource)t.Source);
            return new QueryEngine(model, mapping, _analyzers.ToList(), _dialect, _limits, memoryTables, functions.ToFrozenDictionary(ReferenceEqualityComparer.Instance));
        }
    }
}
