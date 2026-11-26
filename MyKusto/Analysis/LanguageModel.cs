namespace MyKusto
{
    public sealed class LanguageModel
    {
        private readonly Dictionary<string, TableDefinition> _tables;
        private readonly Dictionary<string, FunctionDefinition> _functions;

        public LanguageModel(IEnumerable<TableDefinition> tables, IEnumerable<FunctionDefinition> functions)
        {
            _tables = tables.ToDictionary(t => t.Name);
            _functions = BuiltinFunctions.All.ToDictionary(f => f.Name);
            foreach (var function in functions)
            {
                if (!_functions.TryAdd(function.Name, function))
                    throw new ArgumentException($"Function '{function.Name}' is already defined", nameof(functions));
            }
        }

        public IEnumerable<TableDefinition> Tables => _tables.Values;
        public IEnumerable<FunctionDefinition> Functions => _functions.Values;
        public TableDefinition? FindTable(string name) => _tables.GetValueOrDefault(name);
        public FunctionDefinition? FindFunction(string name) => _functions.GetValueOrDefault(name);
    }
}
