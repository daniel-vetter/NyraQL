namespace MyKusto
{
    public sealed class FunctionCatalog
    {
        private readonly Dictionary<string, FunctionDefinition> _functions;

        public FunctionCatalog(IEnumerable<FunctionDefinition> functions)
        {
            _functions = functions.ToDictionary(f => f.Name);
        }

        public IEnumerable<FunctionDefinition> All => _functions.Values;
        public FunctionDefinition? Find(string name) => _functions.GetValueOrDefault(name);
    }
}
