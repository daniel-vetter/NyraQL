namespace MyKusto
{
    /// <summary>Ein Funktionsaufruf, wie ihn eine SQL-Übersetzung in Code-Form bekommt, siehe <see cref="SqlTranslation.Code"/>.</summary>
    public sealed record SqlCall
    {
        internal SqlCall(IReadOnlyDictionary<string, Lazy<string>> arguments, IReadOnlyDictionary<string, ScalarType> types, string collate, IReadOnlyDictionary<string, string>? constants = null)
        {
            Arguments = arguments;
            Types = types;
            Collate = collate;
            Constants = constants;
        }

        /// <summary>Die nach SQL übersetzten Argumente nach Parametername; nur angegebene Argumente sind enthalten.</summary>
        public IReadOnlyDictionary<string, Lazy<string>> Arguments { get; internal init; }
        /// <summary>Die Typen der Argumente nach Parametername.</summary>
        public IReadOnlyDictionary<string, ScalarType> Types { get; internal init; }
        /// <summary>Die Collation-Klausel des Dialekts für Textvergleiche, eventuell leer.</summary>
        public string Collate { get; internal init; }
        /// <summary>Die Werte der Argumente, die als Textkonstante angegeben sind.</summary>
        public IReadOnlyDictionary<string, string>? Constants { get; internal init; }
        /// <summary>Liefert den Wert eines als Textkonstante angegebenen Arguments oder <c>null</c>.</summary>
        public string? Constant(string name) => Constants?.GetValueOrDefault(name);
        /// <summary>Liefert das übersetzte SQL eines Arguments.</summary>
        public string this[string name] => Arguments[name].Value;
        /// <summary>Ob das Argument angegeben ist.</summary>
        public bool Has(string name) => Arguments.ContainsKey(name);
        /// <summary>Liefert das übersetzte SQL eines Arguments oder, wenn es fehlt, <paramref name="fallback"/>.</summary>
        public string Or(string name, string fallback) => Has(name) ? this[name] : fallback;
        /// <summary>Liefert den Typ eines Arguments, ohne Angabe <see cref="DataType.Any"/>.</summary>
        public ScalarType TypeOf(string name) => Types.GetValueOrDefault(name, DataType.Any);
        /// <summary>Liefert das übersetzte SQL eines Arguments, bei Text mit der Collation des Dialekts.</summary>
        public string Collated(string name) => TypeOf(name) == DataType.String ? this[name] + Collate : this[name];
    }
}
