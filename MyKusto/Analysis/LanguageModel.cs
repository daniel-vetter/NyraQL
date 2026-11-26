namespace MyKusto
{
    public sealed class LanguageModel
    {
        private readonly Dictionary<string, TableDefinition> _tables;
        private readonly Dictionary<string, FunctionDefinition> _functions;
        private readonly Dictionary<string, QueryParameterDefinition> _parameters;

        public LanguageModel(IEnumerable<TableDefinition> tables, IEnumerable<FunctionDefinition> functions, IEnumerable<QueryParameterDefinition>? parameters = null)
        {
            _tables = tables.ToDictionary(t => t.Name);
            _functions = BuiltinFunctions.All.ToDictionary(f => f.Name);
            foreach (var function in functions)
            {
                if (!_functions.TryAdd(function.Name, function))
                    throw new ArgumentException($"Function '{function.Name}' is already defined", nameof(functions));
            }
            _parameters = (parameters ?? []).ToDictionary(p => p.Name);
        }

        public IEnumerable<TableDefinition> Tables => _tables.Values;
        public IEnumerable<FunctionDefinition> Functions => _functions.Values;
        public IEnumerable<QueryParameterDefinition> Parameters => _parameters.Values;
        public TableDefinition? FindTable(string name) => _tables.GetValueOrDefault(name);
        public FunctionDefinition? FindFunction(string name) => _functions.GetValueOrDefault(name);
        public QueryParameterDefinition? FindParameter(string name) => _parameters.GetValueOrDefault(name);
    }
}
