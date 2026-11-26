using System.Text;

namespace MyKusto
{
    public static class BuiltinFunctions
    {
        public static readonly FunctionDefinition Strlen = new("strlen",
        [
            new ParameterDefinition("text", ScalarType.String, Description: "Der Text, dessen Länge bestimmt wird."),
        ], DataType.Long, Description: "Liefert die Anzahl der Zeichen eines Texts.", Implementation: FunctionImplementation.Sync(StrlenImplementation));
        public static readonly FunctionDefinition Substring = new("substring",
        [
            new ParameterDefinition("text", ScalarType.String, Description: "Der Text, aus dem ausgeschnitten wird."),
            new ParameterDefinition("start", ScalarType.Long, Description: "Position des ersten Zeichens, beginnend bei 0."),
            new ParameterDefinition("length", ScalarType.Long, IsRequired: false, Description: "Anzahl der Zeichen. Ohne Angabe bis zum Ende des Texts."),
        ], DataType.String, Description: "Schneidet einen Teil aus einem Text aus.", Implementation: FunctionImplementation.Sync(SubstringImplementation));
        public static readonly FunctionDefinition Now = new("now", [], DataType.DateTime,
            Description: "Liefert den aktuellen Zeitpunkt in UTC.", Implementation: FunctionImplementation.Sync(_ => UtcNow()));
        public static readonly FunctionDefinition Ago = new("ago",
        [
            new ParameterDefinition("value", ScalarType.TimeSpan, Description: "Die Zeitspanne, z. B. 90d, 12h oder 30m."),
        ], DataType.DateTime, Description: "Liefert den Zeitpunkt, der die angegebene Zeitspanne vor jetzt (UTC) liegt.",
            Implementation: FunctionImplementation.Sync(i => i.Arguments.GetValueOrDefault("value") is TimeSpan span ? UtcNow() - span : null));
        public static readonly FunctionDefinition Count = new("count", [], DataType.Long,
            Description: "Zählt die Zeilen der Gruppe.", IsAggregate: true);
        public static readonly FunctionDefinition Sum = new("sum", [AggregateValue("Die Zahl, die summiert wird.")],
            c => ArgumentType(c) is var type && Types.IsNumeric(type) ? new ScalarDataType(type) : null,
            Description: "Summiert die Werte der Gruppe. Leere Werte werden übersprungen.", IsAggregate: true);
        public static readonly FunctionDefinition Avg = new("avg", [AggregateValue("Die Zahl, deren Mittelwert gebildet wird.")],
            c => ArgumentType(c) switch
            {
                ScalarType.Real => DataType.Real,
                ScalarType.Long or ScalarType.Decimal => DataType.Decimal,
                _ => null,
            },
            Description: "Bildet den Mittelwert der Gruppe. Leere Werte werden übersprungen.", IsAggregate: true);
        public static readonly FunctionDefinition Min = new("min", [AggregateValue("Der Wert, dessen Minimum gesucht wird.", ScalarType.Unknown)],
            c => ArgumentType(c) is var type and not ScalarType.Unknown ? new ScalarDataType(type) : null,
            Description: "Liefert den kleinsten Wert der Gruppe.", IsAggregate: true);
        public static readonly FunctionDefinition Max = new("max", [AggregateValue("Der Wert, dessen Maximum gesucht wird.", ScalarType.Unknown)],
            c => ArgumentType(c) is var type and not ScalarType.Unknown ? new ScalarDataType(type) : null,
            Description: "Liefert den größten Wert der Gruppe.", IsAggregate: true);
        public static readonly FunctionDefinition DistinctCount = new("dcount", [AggregateValue("Der Wert, dessen verschiedene Ausprägungen gezählt werden.", ScalarType.Unknown)], DataType.Long,
            Description: "Zählt die verschiedenen Werte der Gruppe. Leere Werte zählen nicht.", IsAggregate: true);
        public static readonly IReadOnlyList<FunctionDefinition> All = [Strlen, Substring, Now, Ago, Count, Sum, Avg, Min, Max, DistinctCount];

        private static ParameterDefinition AggregateValue(string description, ScalarType type = ScalarType.Decimal) =>
            new("value", type, Description: description);

        private static ScalarType ArgumentType(ReturnTypeContext context) =>
            context.ArgumentTypes.GetValueOrDefault("value", ScalarType.Unknown);

        private static DateTime UtcNow() => DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified);

        private static object? StrlenImplementation(FunctionInvocation invocation)
        {
            var text = invocation.Get<string>("text");
            return text == null ? null : (long)text.EnumerateRunes().Count();
        }

        private static object? SubstringImplementation(FunctionInvocation invocation)
        {
            var text = invocation.Get<string>("text");
            if (text == null || !invocation.Has("start") || (invocation.Arguments.ContainsKey("length") && !invocation.Has("length")))
                return null;

            var runes = text.EnumerateRunes().ToArray();
            var start = invocation.Get<long>("start");
            var end = (long)runes.Length;
            if (invocation.Has("length"))
            {
                var length = invocation.Get<long>("length");
                if (length < 0)
                    throw new InvalidOperationException("negative substring length not allowed");
                end = Math.Min(end, start + length);
            }

            var from = Math.Clamp(start, 0, runes.Length);
            var result = new StringBuilder();
            for (var i = from; i < end; i++)
                result.Append(runes[i].ToString());
            return result.ToString();
        }
    }
}
