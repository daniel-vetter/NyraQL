namespace MyKusto
{
    public sealed record SqlQuery(string Sql, IReadOnlyList<object?> Parameters, IReadOnlyList<string>? ParameterNames = null, Func<object?, object?>? ConvertValue = null)
    {
        public SqlQuery Bind(IReadOnlyDictionary<string, object?> values) => this with
        {
            Parameters = Parameters
                .Select(p => p is QueryParameterPlaceholder placeholder ? Convert(QueryParameters.GetValue(values, placeholder.Name)) : p)
                .ToList(),
        };

        private object? Convert(object? value) => ConvertValue == null ? value : ConvertValue(value);
    }

    public sealed record QueryParameterPlaceholder(string Name)
    {
        public override string ToString() => "@" + Name;
    }
}
