namespace DVetter.NyraQL
{
    /// <summary>A function call as a code-based SQL translation receives it; see <see cref="SqlTranslation.Code"/>.</summary>
    public sealed record SqlCall
    {
        internal SqlCall(IReadOnlyDictionary<string, Lazy<string>> arguments, IReadOnlyDictionary<string, ScalarType> types, string collate, IReadOnlyDictionary<string, string>? constants = null)
        {
            Arguments = arguments;
            Types = types;
            Collate = collate;
            Constants = constants;
        }

        /// <summary>The arguments translated to SQL, by parameter name; only given arguments are included.</summary>
        public IReadOnlyDictionary<string, Lazy<string>> Arguments { get; internal init; }
        /// <summary>The types of the arguments by parameter name.</summary>
        public IReadOnlyDictionary<string, ScalarType> Types { get; internal init; }
        /// <summary>The dialect's collation clause for string comparisons; may be empty.</summary>
        public string Collate { get; internal init; }
        /// <summary>The values of the arguments given as string constants.</summary>
        public IReadOnlyDictionary<string, string>? Constants { get; internal init; }
        /// <summary>Returns the value of an argument given as a string constant, or <c>null</c>.</summary>
        public string? Constant(string name) => Constants?.GetValueOrDefault(name);
        /// <summary>Returns the translated SQL of an argument.</summary>
        public string this[string name] => Arguments[name].Value;
        /// <summary>Whether the argument is given.</summary>
        public bool Has(string name) => Arguments.ContainsKey(name);
        /// <summary>Returns the translated SQL of an argument or, if it is missing, <paramref name="fallback"/>.</summary>
        public string Or(string name, string fallback) => Has(name) ? this[name] : fallback;
        /// <summary>Returns the type of an argument; <see cref="DataType.Any"/> if it is not given.</summary>
        public ScalarType TypeOf(string name) => Types.GetValueOrDefault(name, DataType.Any);
        /// <summary>Returns the translated SQL of an argument, with the dialect's collation for strings.</summary>
        public string Collated(string name) => TypeOf(name) == DataType.String ? this[name] + Collate : this[name];
    }
}
