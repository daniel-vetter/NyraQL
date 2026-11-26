namespace MyKusto
{
    public sealed record SqlQuery
    {
        internal SqlQuery(string sql, IReadOnlyList<object?> parameters, IReadOnlyList<string>? parameterNames = null, Func<object?, object?>? convertValue = null)
        {
            Sql = sql;
            Parameters = parameters;
            ParameterNames = parameterNames;
            ConvertValue = convertValue;
        }

        public string Sql { get; internal init; }
        public IReadOnlyList<object?> Parameters { get; internal init; }
        public IReadOnlyList<string>? ParameterNames { get; internal init; }
        public Func<object?, object?>? ConvertValue { get; internal init; }
        public SqlQuery Bind(IReadOnlyDictionary<string, object?> values, IReadOnlyDictionary<string, object?>? context = null) => this with
        {
            Parameters = Parameters
                .Select(p => p switch
                {
                    QueryParameterPlaceholder parameter => Convert(QueryParameters.GetValue(values, parameter.Name)),
                    ContextValuePlaceholder placeholder => Convert(context != null && context.TryGetValue(placeholder.Name, out var value)
                        ? value
                        : throw new ArgumentException($"No context value for '{{{placeholder.Name}}}'; the query is not executed", nameof(context))),
                    _ => p,
                })
                .ToList(),
        };

        private object? Convert(object? value) => ConvertValue == null ? value : ConvertValue(value);
    }

    public sealed record QueryParameterPlaceholder(string Name)
    {
        public override string ToString() => "@" + Name;
    }

    public sealed record ContextValuePlaceholder(string Name)
    {
        public override string ToString() => "{" + Name + "}";
    }
}
