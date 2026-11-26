namespace MyKusto
{
    public sealed record SqlCall(IReadOnlyDictionary<string, Lazy<string>> Arguments, IReadOnlyDictionary<string, ScalarType> Types, string Collate, IReadOnlyDictionary<string, string>? Constants = null)
    {
        public string? Constant(string name) => Constants?.GetValueOrDefault(name);
        public string this[string name] => Arguments[name].Value;
        public bool Has(string name) => Arguments.ContainsKey(name);
        public string Or(string name, string fallback) => Has(name) ? this[name] : fallback;
        public ScalarType TypeOf(string name) => Types.GetValueOrDefault(name, DataType.Any);
        public string Collated(string name) => TypeOf(name) == DataType.String ? this[name] + Collate : this[name];
    }
}
