namespace MyKusto
{
    public sealed record SqlCall
    {
        internal SqlCall(IReadOnlyDictionary<string, Lazy<string>> arguments, IReadOnlyDictionary<string, ScalarType> types, string collate, IReadOnlyDictionary<string, string>? constants = null)
        {
            Arguments = arguments;
            Types = types;
            Collate = collate;
            Constants = constants;
        }

        public IReadOnlyDictionary<string, Lazy<string>> Arguments { get; internal init; }
        public IReadOnlyDictionary<string, ScalarType> Types { get; internal init; }
        public string Collate { get; internal init; }
        public IReadOnlyDictionary<string, string>? Constants { get; internal init; }
        public string? Constant(string name) => Constants?.GetValueOrDefault(name);
        public string this[string name] => Arguments[name].Value;
        public bool Has(string name) => Arguments.ContainsKey(name);
        public string Or(string name, string fallback) => Has(name) ? this[name] : fallback;
        public ScalarType TypeOf(string name) => Types.GetValueOrDefault(name, DataType.Any);
        public string Collated(string name) => TypeOf(name) == DataType.String ? this[name] + Collate : this[name];
    }
}
