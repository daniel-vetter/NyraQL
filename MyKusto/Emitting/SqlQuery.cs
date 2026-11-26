namespace MyKusto
{
    public sealed record SqlQuery(string Sql, IReadOnlyList<object?> Parameters)
    {
        public SqlQuery Bind(IReadOnlyDictionary<string, object?> values) => this with
        {
            Parameters = Parameters.Select(p => p is QueryParameterPlaceholder placeholder ? QueryParameters.GetValue(values, placeholder.Name) : p).ToList(),
        };
    }

    public sealed record QueryParameterPlaceholder(string Name)
    {
        public override string ToString() => "@" + Name;
    }
}
