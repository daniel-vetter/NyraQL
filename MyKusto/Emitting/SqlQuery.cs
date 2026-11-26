namespace MyKusto
{
    /// <summary>Die erzeugte SQL einer Abfrage mit ihren Parametern.</summary>
    public sealed record SqlQuery
    {
        internal SqlQuery(string sql, IReadOnlyList<object?> parameters, IReadOnlyList<string>? parameterNames = null, Func<object?, object?>? convertValue = null)
        {
            Sql = sql;
            Parameters = parameters;
            ParameterNames = parameterNames;
            ConvertValue = convertValue;
        }

        /// <summary>Der SQL-Text.</summary>
        public string Sql { get; internal init; }
        /// <summary>Die Werte der Parameter in der Reihenfolge ihrer Platzhalter; vor <see cref="Bind"/> stehen für Parameter und Kontextwerte Platzhalter.</summary>
        public IReadOnlyList<object?> Parameters { get; internal init; }
        /// <summary>Die Namen der Parameter, wenn der Dialekt benannte Parameter verwendet.</summary>
        public IReadOnlyList<string>? ParameterNames { get; internal init; }
        /// <summary>Wandelt Werte vor der Übergabe an die Datenbank um, wenn der Dialekt das braucht.</summary>
        public Func<object?, object?>? ConvertValue { get; internal init; }
        /// <summary>Ersetzt die Platzhalter durch Werte der Parameter und des Kontexts.</summary>
        /// <exception cref="ArgumentException">Ein Kontextwert fehlt; die Abfrage wird dann nicht ausgeführt.</exception>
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

    /// <summary>Platzhalter für den Wert eines Parameters in <see cref="SqlQuery.Parameters"/>.</summary>
    /// <param name="Name">Der Name des Parameters ohne <c>@</c>.</param>
    public sealed record QueryParameterPlaceholder(string Name)
    {
        /// <inheritdoc/>
        public override string ToString() => "@" + Name;
    }

    /// <summary>Platzhalter für einen Kontextwert wie <c>{tenant}</c> in <see cref="SqlQuery.Parameters"/>.</summary>
    /// <param name="Name">Der Name des Kontextwerts.</param>
    public sealed record ContextValuePlaceholder(string Name)
    {
        /// <inheritdoc/>
        public override string ToString() => "{" + Name + "}";
    }
}
