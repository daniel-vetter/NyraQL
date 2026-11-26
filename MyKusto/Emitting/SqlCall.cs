namespace MyKusto
{
    public sealed record SqlCall(IReadOnlyDictionary<string, string> Arguments, IReadOnlyDictionary<string, ScalarType> Types, string Collate)
    {
        public string this[string name] => Arguments[name];
        public bool Has(string name) => Arguments.ContainsKey(name);
        public string Or(string name, string fallback) => Arguments.GetValueOrDefault(name, fallback);
        public ScalarType TypeOf(string name) => Types.GetValueOrDefault(name, DataType.Any);
        public string Collated(string name) => TypeOf(name) == DataType.String ? this[name] + Collate : this[name];
    }
}
