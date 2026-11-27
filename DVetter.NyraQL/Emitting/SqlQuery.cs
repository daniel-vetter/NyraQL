namespace DVetter.NyraQL
{
    /// <summary>The generated SQL of a query with its parameters.</summary>
    public sealed record SqlQuery
    {
        internal SqlQuery(string sql, IReadOnlyList<object?> parameters, IReadOnlyList<string>? parameterNames = null, Func<object?, object?>? convertValue = null)
        {
            Sql = sql;
            Parameters = parameters;
            ParameterNames = parameterNames;
            ConvertValue = convertValue;
        }

        /// <summary>The SQL text.</summary>
        public string Sql { get; internal init; }
        /// <summary>The parameter values in the order of their placeholders; before <see cref="Bind"/>, parameters and context values are represented by placeholders.</summary>
        public IReadOnlyList<object?> Parameters { get; internal init; }
        /// <summary>The names of the parameters if the dialect uses named parameters.</summary>
        public IReadOnlyList<string>? ParameterNames { get; internal init; }
        /// <summary>Converts values before they are passed to the database, if the dialect requires it.</summary>
        public Func<object?, object?>? ConvertValue { get; internal init; }
        /// <summary>Replaces the placeholders with the values of the parameters and the context.</summary>
        /// <exception cref="ArgumentException">A context value is missing; the query is then not executed.</exception>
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

    /// <summary>Placeholder for the value of a parameter in <see cref="SqlQuery.Parameters"/>.</summary>
    /// <param name="Name">The name of the parameter without <c>@</c>.</param>
    public sealed record QueryParameterPlaceholder(string Name)
    {
        /// <inheritdoc/>
        public override string ToString() => "@" + Name;
    }

    /// <summary>Placeholder for a context value such as <c>{tenant}</c> in <see cref="SqlQuery.Parameters"/>.</summary>
    /// <param name="Name">The name of the context value.</param>
    public sealed record ContextValuePlaceholder(string Name)
    {
        /// <inheritdoc/>
        public override string ToString() => "{" + Name + "}";
    }
}
