using System.Collections.Frozen;

namespace DVetter.NyraQL
{
    public sealed class LanguageModel
    {
        private readonly FrozenDictionary<string, TableDefinition> _tables;
        private readonly FrozenDictionary<string, FunctionDefinition> _functions;
        private readonly FrozenDictionary<string, QueryParameterDefinition> _parameters;

        internal LanguageModel(IEnumerable<TableDefinition> tables, IEnumerable<FunctionDefinition> functions, IEnumerable<QueryParameterDefinition>? parameters = null, IEnumerable<FunctionDefinition>? replacements = null)
        {
            _tables = tables.ToFrozenDictionary(t => t.Name);
            var allFunctions = BuiltinFunctions.All.ToDictionary(f => f.Name);
            foreach (var replacement in replacements ?? [])
            {
                if (!allFunctions.TryGetValue(replacement.Name, out var builtin))
                    throw new ArgumentException($"'{replacement.Name}' is not a built-in function; add it with AddFunction", nameof(replacements));
                if (builtin.IsAggregate)
                    throw new ArgumentException($"The aggregation '{replacement.Name}' cannot be replaced", nameof(replacements));
                allFunctions[replacement.Name] = replacement;
            }
            foreach (var function in functions.Concat(replacements ?? []))
            {
                if (function.ReturnType == null && function.ReturnTypeOf == null)
                    throw new ArgumentException($"Function '{function.Name}' needs a ReturnType or ReturnTypeOf", nameof(functions));
            }
            foreach (var function in functions)
            {
                if (!allFunctions.TryAdd(function.Name, function))
                    throw new ArgumentException($"Function '{function.Name}' is already defined", nameof(functions));
            }
            _functions = allFunctions.ToFrozenDictionary();
            _parameters = (parameters ?? []).ToFrozenDictionary(p => p.Name);
        }

        public IEnumerable<TableDefinition> Tables => _tables.Values;
        public IEnumerable<FunctionDefinition> Functions => _functions.Values;
        public IEnumerable<QueryParameterDefinition> Parameters => _parameters.Values;
        public TableDefinition? FindTable(string name) => _tables.GetValueOrDefault(name);
        public FunctionDefinition? FindFunction(string name) => _functions.GetValueOrDefault(name);
        public QueryParameterDefinition? FindParameter(string name) => _parameters.GetValueOrDefault(name);
    }
}
