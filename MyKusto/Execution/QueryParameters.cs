namespace MyKusto
{
    public static class QueryParameters
    {
        public static IReadOnlyDictionary<string, object?> Normalize(LanguageModel model, IReadOnlyDictionary<string, object?>? values)
        {
            var result = new Dictionary<string, object?>();
            foreach (var (name, value) in values ?? new Dictionary<string, object?>())
            {
                var key = name.TrimStart('@');
                var definition = model.FindParameter(key) ?? throw new ArgumentException($"Unknown parameter '@{key}'", nameof(values));
                try
                {
                    result[key] = SqlReader.Normalize(value, definition.Type);
                }
                catch (Exception e) when (e is FormatException or InvalidCastException or OverflowException)
                {
                    throw new ArgumentException($"Value for parameter '@{key}' must be a {Types.GetDisplayName(definition.Type)}", nameof(values), e);
                }
                if (definition.Type == ScalarType.TimeSpan && result[key] is not (null or TimeSpan))
                    throw new ArgumentException($"Value for parameter '@{key}' must be a timespan", nameof(values));
            }
            return result;
        }

        public static object? GetValue(IReadOnlyDictionary<string, object?> values, string name) =>
            values.TryGetValue(name, out var value) ? value : throw new ArgumentException($"No value for parameter '@{name}'");
    }
}
