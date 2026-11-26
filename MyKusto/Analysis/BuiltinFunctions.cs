using System.Text;

namespace MyKusto
{
    public static class BuiltinFunctions
    {
        public static readonly FunctionDefinition Strlen = new("strlen",
        [
            new ParameterDefinition("text", DataType.String, Description: "Der Text, dessen Länge bestimmt wird."),
        ], DataType.Long, Description: "Liefert die Anzahl der Zeichen eines Texts.", Implementation: FunctionImplementation.Sync(StrlenImplementation));
        public static readonly FunctionDefinition Substring = new("substring",
        [
            new ParameterDefinition("text", DataType.String, Description: "Der Text, aus dem ausgeschnitten wird."),
            new ParameterDefinition("start", DataType.Long, Description: "Position des ersten Zeichens, beginnend bei 0."),
            new ParameterDefinition("length", DataType.Long, IsRequired: false, Description: "Anzahl der Zeichen. Ohne Angabe bis zum Ende des Texts."),
        ], DataType.String, Description: "Schneidet einen Teil aus einem Text aus.", Implementation: FunctionImplementation.Sync(SubstringImplementation));
        public static readonly FunctionDefinition Now = new("now", [], DataType.DateTime,
            Description: "Liefert den aktuellen Zeitpunkt in UTC.", Implementation: FunctionImplementation.Sync(_ => UtcNow()));
        public static readonly FunctionDefinition Ago = new("ago",
        [
            new ParameterDefinition("value", DataType.TimeSpan, Description: "Die Zeitspanne, z. B. 90d, 12h oder 30m."),
        ], DataType.DateTime, Description: "Liefert den Zeitpunkt, der die angegebene Zeitspanne vor jetzt (UTC) liegt.",
            Implementation: FunctionImplementation.Sync(i => i.Arguments.GetValueOrDefault("value") is TimeSpan span ? UtcNow() - span : null));
        public static readonly FunctionDefinition Count = new("count", [], DataType.Long,
            Description: "Zählt die Zeilen der Gruppe.", IsAggregate: true);
        public static readonly FunctionDefinition Sum = new("sum", [AggregateValue("Die Zahl, die summiert wird.")],
            c => ArgumentType(c) is var type && Types.IsNumeric(type) ? type : null,
            Description: "Summiert die Werte der Gruppe. Leere Werte werden übersprungen.", IsAggregate: true);
        public static readonly FunctionDefinition Avg = new("avg", [AggregateValue("Die Zahl, deren Mittelwert gebildet wird.")],
            c => ArgumentType(c) switch
            {
                RealType => DataType.Real,
                LongType or DecimalType => DataType.Decimal,
                _ => null,
            },
            Description: "Bildet den Mittelwert der Gruppe. Leere Werte werden übersprungen.", IsAggregate: true);
        public static readonly FunctionDefinition Min = new("min", [AggregateValue("Der Wert, dessen Minimum gesucht wird.", DataType.Any)],
            c => ArgumentType(c) is var type and not AnyType ? type : null,
            Description: "Liefert den kleinsten Wert der Gruppe.", IsAggregate: true);
        public static readonly FunctionDefinition Max = new("max", [AggregateValue("Der Wert, dessen Maximum gesucht wird.", DataType.Any)],
            c => ArgumentType(c) is var type and not AnyType ? type : null,
            Description: "Liefert den größten Wert der Gruppe.", IsAggregate: true);
        public static readonly FunctionDefinition DistinctCount = new("dcount", [AggregateValue("Der Wert, dessen verschiedene Ausprägungen gezählt werden.", DataType.Any)], DataType.Long,
            Description: "Zählt die verschiedenen Werte der Gruppe. Leere Werte zählen nicht.", IsAggregate: true);
        public static readonly FunctionDefinition IsNull = new("isnull", [AnyValue("Der Wert, der geprüft wird.")], DataType.Bool,
            Description: "Prüft, ob ein Wert leer (null) ist.", Implementation: FunctionImplementation.Sync(i => Value(i) == null));
        public static readonly FunctionDefinition IsNotNull = new("isnotnull", [AnyValue("Der Wert, der geprüft wird.")], DataType.Bool,
            Description: "Prüft, ob ein Wert nicht leer (null) ist.", Implementation: FunctionImplementation.Sync(i => Value(i) != null));
        public static readonly FunctionDefinition IsEmpty = new("isempty", [Text("Der Text, der geprüft wird.", "value")], DataType.Bool,
            Description: "Prüft, ob ein Text null oder leer ist.", Implementation: FunctionImplementation.Sync(i => string.IsNullOrEmpty(i.Get<string>("value"))));
        public static readonly FunctionDefinition IsNotEmpty = new("isnotempty", [Text("Der Text, der geprüft wird.", "value")], DataType.Bool,
            Description: "Prüft, ob ein Text weder null noch leer ist.", Implementation: FunctionImplementation.Sync(i => !string.IsNullOrEmpty(i.Get<string>("value"))));
        public static readonly FunctionDefinition Coalesce = new("coalesce",
        [
            new ParameterDefinition("value", DataType.Any, Description: "Der Wert, der bevorzugt wird."),
            new ParameterDefinition("otherwise", DataType.Any, Description: "Der Ersatz, falls der Wert null ist."),
        ], c => Unified(c, "value", "otherwise"),
            Description: "Liefert den Wert oder, falls er null ist, den Ersatz.",
            Implementation: FunctionImplementation.Sync(i => i.Arguments.GetValueOrDefault("value") ?? i.Arguments.GetValueOrDefault("otherwise")))
        {
            Validate = c => SameType(c, "value", "otherwise"),
        };
        public static readonly FunctionDefinition Iff = new("iff",
        [
            new ParameterDefinition("condition", DataType.Bool, Description: "Die Bedingung."),
            new ParameterDefinition("then", DataType.Any, Description: "Der Wert, wenn die Bedingung zutrifft."),
            new ParameterDefinition("else", DataType.Any, Description: "Der Wert sonst, auch wenn die Bedingung null ist."),
        ], c => Unified(c, "then", "else"),
            Description: "Wählt abhängig von einer Bedingung einen von zwei Werten.",
            Implementation: FunctionImplementation.Sync(i => i.Arguments.GetValueOrDefault("condition") is true ? i.Arguments.GetValueOrDefault("then") : i.Arguments.GetValueOrDefault("else")))
        {
            Validate = c => SameType(c, "then", "else"),
        };
        public static readonly FunctionDefinition ToLower = new("tolower", [Text("Der Text, der umgewandelt wird.")], DataType.String,
            Description: "Wandelt einen Text in Kleinbuchstaben um.", Implementation: FunctionImplementation.Sync(i => i.Get<string>("text")?.ToLowerInvariant()));
        public static readonly FunctionDefinition ToUpper = new("toupper", [Text("Der Text, der umgewandelt wird.")], DataType.String,
            Description: "Wandelt einen Text in Großbuchstaben um.", Implementation: FunctionImplementation.Sync(i => i.Get<string>("text")?.ToUpperInvariant()));
        public static readonly FunctionDefinition Trim = new("trim", [Text("Der Text, der gekürzt wird.")], DataType.String,
            Description: "Entfernt Leerzeichen am Anfang und Ende.", Implementation: FunctionImplementation.Sync(i => i.Get<string>("text")?.Trim(' ')));
        public static readonly FunctionDefinition Replace = new("replace",
        [
            Text("Der Text, in dem ersetzt wird."),
            new ParameterDefinition("find", DataType.String, Description: "Der Teil, der ersetzt wird. Groß-/Kleinschreibung zählt."),
            new ParameterDefinition("with", DataType.String, Description: "Der neue Teil."),
        ], DataType.String, Description: "Ersetzt alle Vorkommen eines Teils.", Implementation: FunctionImplementation.Sync(ReplaceImplementation));
        public static readonly FunctionDefinition Round = new("round",
        [
            new ParameterDefinition("value", DataType.Decimal, Description: "Die Zahl, die gerundet wird."),
            new ParameterDefinition("digits", DataType.Long, IsRequired: false, Description: "Anzahl der Nachkommastellen, Standard 0. Negativ rundet auf Zehner, Hunderter usw."),
        ], c => NumericArgument(c), Description: "Rundet kaufmännisch (0,5 wird von der Null weg gerundet).", Implementation: FunctionImplementation.Sync(RoundImplementation));
        public static readonly FunctionDefinition Abs = new("abs", [new ParameterDefinition("value", DataType.Decimal, Description: "Die Zahl.")],
            c => NumericArgument(c), Description: "Liefert den Betrag einer Zahl.", Implementation: FunctionImplementation.Sync(AbsImplementation));
        public static readonly FunctionDefinition ToStringFunction = new("tostring", [AnyValue("Der Wert, der umgewandelt wird.")], DataType.String,
            Description: "Wandelt einen Wert in Text um.", Implementation: FunctionImplementation.Sync(i => Conversions.ToText(Value(i))))
        {
            Validate = c => ArgumentType(c) == DataType.TimeSpan ? "tostring does not support timespan" : null,
        };
        public static readonly FunctionDefinition ToLong = new("tolong", [AnyValue("Der Wert, der umgewandelt wird.")], DataType.Long,
            Description: "Wandelt einen Text oder eine Zahl in eine ganze Zahl um. Zahlen werden gerundet.", Implementation: FunctionImplementation.Sync(i => Conversions.ToLong(Value(i))))
        {
            Validate = c => ArgumentType(c) is StringType or AnyType || Types.IsNumeric(ArgumentType(c)) ? null : $"tolong does not support {Types.GetDisplayName(ArgumentType(c))}",
        };
        public static readonly FunctionDefinition ToDecimal = new("todecimal", [AnyValue("Der Wert, der umgewandelt wird.")], DataType.Decimal,
            Description: "Wandelt einen Text oder eine Zahl in eine Dezimalzahl um.", Implementation: FunctionImplementation.Sync(i => Conversions.ToDecimal(Value(i))))
        {
            Validate = c => ArgumentType(c) is StringType or AnyType || Types.IsNumeric(ArgumentType(c)) ? null : $"todecimal does not support {Types.GetDisplayName(ArgumentType(c))}",
        };
        public static readonly FunctionDefinition ToReal = new("toreal", [AnyValue("Der Wert, der umgewandelt wird.")], DataType.Real,
            Description: "Wandelt einen Text oder eine Zahl in eine Gleitkommazahl um.", Implementation: FunctionImplementation.Sync(i => Conversions.ToReal(Value(i))))
        {
            Validate = c => ArgumentType(c) is StringType or AnyType || Types.IsNumeric(ArgumentType(c)) ? null : $"toreal does not support {Types.GetDisplayName(ArgumentType(c))}",
        };
        public static readonly IReadOnlyList<FunctionDefinition> All =
        [
            Strlen, Substring, Now, Ago, Count, Sum, Avg, Min, Max, DistinctCount,
            IsNull, IsNotNull, IsEmpty, IsNotEmpty, Coalesce, Iff, ToLower, ToUpper, Trim, Replace, Round, Abs, ToStringFunction, ToLong, ToDecimal, ToReal,
            .. DateFunctions.All,
        ];

        private static ParameterDefinition AnyValue(string description) => new("value", DataType.Any, Description: description);

        private static ParameterDefinition Text(string description, string name = "text") => new(name, DataType.String, Description: description);

        private static object? Value(FunctionInvocation invocation) => invocation.Arguments.GetValueOrDefault("value");

        private static DataType? NumericArgument(ReturnTypeContext context) =>
            ArgumentType(context) is var type && Types.IsNumeric(type) ? type : null;

        private static DataType? Unified(ReturnTypeContext context, string first, string second) =>
            Types.Unify(context.ArgumentTypes.GetValueOrDefault(first, DataType.Any), context.ArgumentTypes.GetValueOrDefault(second, DataType.Any)) is { } type and not AnyType
                ? type
                : null;

        private static string? SameType(ReturnTypeContext context, string first, string second)
        {
            var left = context.ArgumentTypes.GetValueOrDefault(first, DataType.Any);
            var right = context.ArgumentTypes.GetValueOrDefault(second, DataType.Any);
            return Types.Unify(left, right) == null ? $"'{first}' and '{second}' must have compatible types, got {Types.GetDisplayName(left)} and {Types.GetDisplayName(right)}" : null;
        }

        private static object? ReplaceImplementation(FunctionInvocation invocation)
        {
            var text = invocation.Get<string>("text");
            var find = invocation.Get<string>("find");
            var with = invocation.Get<string>("with");
            if (text == null || find == null || with == null)
                return null;
            return find.Length == 0 ? text : text.Replace(find, with, StringComparison.Ordinal);
        }

        private static object? RoundImplementation(FunctionInvocation invocation)
        {
            var digits = invocation.Arguments.TryGetValue("digits", out var value) ? value as long? : 0;
            if (digits == null)
                return null;
            return Value(invocation) switch
            {
                null => null,
                long number => (long)Conversions.Round(number, digits.Value),
                decimal number => Conversions.Round(number, digits.Value),
                double number => (double)Conversions.Round(Conversions.ToDecimal(number)!.Value, digits.Value),
                var other => throw new QueryRuntimeException($"Expected a number, got '{other}'"),
            };
        }

        private static object? AbsImplementation(FunctionInvocation invocation) => Value(invocation) switch
        {
            null => null,
            long number => number == long.MinValue ? throw new QueryRuntimeException("Value out of range") : Math.Abs(number),
            decimal number => Math.Abs(number),
            double number => Math.Abs(number),
            var other => throw new QueryRuntimeException($"Expected a number, got '{other}'"),
        };

        private static ParameterDefinition AggregateValue(string description, ScalarType? type = null) =>
            new("value", type ?? DataType.Decimal, Description: description);

        private static ScalarType ArgumentType(ReturnTypeContext context) =>
            context.ArgumentTypes.GetValueOrDefault("value", DataType.Any);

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
                    throw new QueryRuntimeException("negative substring length not allowed");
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
