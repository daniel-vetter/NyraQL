using System.Text;

namespace MyKusto
{
    /// <summary>Die Definitionen der eingebauten Funktionen.</summary>
    public static class BuiltinFunctions
    {
        /// <summary>Die eingebaute Funktion <c>strlen</c>: Liefert die Anzahl der Zeichen eines Texts.</summary>
        public static readonly FunctionDefinition Strlen = new()
        {
            Name = "strlen",
            Parameters = [
                new ParameterDefinition("text", DataType.String, Description: "Der Text, dessen Länge bestimmt wird."),
            ],
            ReturnType = DataType.Long,
            Description = "Liefert die Anzahl der Zeichen eines Texts.",
            Implementation = FunctionImplementation.Sync(StrlenImplementation),
        };
        /// <summary>Die eingebaute Funktion <c>substring</c>: Schneidet einen Teil aus einem Text aus.</summary>
        public static readonly FunctionDefinition Substring = new()
        {
            Name = "substring",
            Parameters = [
                new ParameterDefinition("text", DataType.String, Description: "Der Text, aus dem ausgeschnitten wird."),
                new ParameterDefinition("start", DataType.Long, Description: "Position des ersten Zeichens, beginnend bei 0."),
                new ParameterDefinition("length", DataType.Long, IsRequired: false, Description: "Anzahl der Zeichen. Ohne Angabe bis zum Ende des Texts."),
            ],
            ReturnType = DataType.String,
            Description = "Schneidet einen Teil aus einem Text aus.",
            Implementation = FunctionImplementation.Sync(SubstringImplementation),
        };
        /// <summary>Die eingebaute Funktion <c>now</c>: Liefert den aktuellen Zeitpunkt in UTC.</summary>
        public static readonly FunctionDefinition Now = new()
        {
            Name = "now",
            ReturnType = DataType.DateTime,
            Description = "Liefert den aktuellen Zeitpunkt in UTC.",
            Implementation = FunctionImplementation.Sync(_ => UtcNow()),
        };
        /// <summary>Die eingebaute Funktion <c>ago</c>: Liefert den Zeitpunkt, der die angegebene Zeitspanne vor jetzt (UTC) liegt.</summary>
        public static readonly FunctionDefinition Ago = new()
        {
            Name = "ago",
            Parameters = [
                new ParameterDefinition("value", DataType.TimeSpan, Description: "Die Zeitspanne, z. B. 90d, 12h oder 30m."),
            ],
            ReturnType = DataType.DateTime,
            Description = "Liefert den Zeitpunkt, der die angegebene Zeitspanne vor jetzt (UTC) liegt.",
            Implementation = FunctionImplementation.Sync(i => i.Arguments.GetValueOrDefault("value") is TimeSpan span ? UtcNow() - span : null),
        };
        /// <summary>Die eingebaute Funktion <c>count</c>: Zählt die Zeilen der Gruppe.</summary>
        public static readonly FunctionDefinition Count = new()
        {
            Name = "count",
            ReturnType = DataType.Long,
            Description = "Zählt die Zeilen der Gruppe.",
            IsAggregate = true,
        };
        /// <summary>Die eingebaute Funktion <c>sum</c>: Summiert die Werte der Gruppe.</summary>
        public static readonly FunctionDefinition Sum = new()
        {
            Name = "sum",
            Parameters = [AggregateValue("Die Zahl, die summiert wird.")],
            ReturnTypeOf = c => ArgumentType(c) is var type && Types.IsNumeric(type) ? type : null,
            Description = "Summiert die Werte der Gruppe. Leere Werte werden übersprungen.",
            IsAggregate = true,
        };
        /// <summary>Die eingebaute Funktion <c>avg</c>: Bildet den Mittelwert der Gruppe.</summary>
        public static readonly FunctionDefinition Avg = new()
        {
            Name = "avg",
            Parameters = [AggregateValue("Die Zahl, deren Mittelwert gebildet wird.")],
            ReturnTypeOf = c => ArgumentType(c) switch
            {
                RealType => DataType.Real,
                LongType or DecimalType => DataType.Decimal,
                _ => null,
            },
            Description = "Bildet den Mittelwert der Gruppe. Leere Werte werden übersprungen.",
            IsAggregate = true,
        };
        /// <summary>Die eingebaute Funktion <c>min</c>: Liefert den kleinsten Wert der Gruppe.</summary>
        public static readonly FunctionDefinition Min = new()
        {
            Name = "min",
            Parameters = [AggregateValue("Der Wert, dessen Minimum gesucht wird.", DataType.Any)],
            ReturnTypeOf = c => ArgumentType(c) is var type and not AnyType ? type : null,
            Description = "Liefert den kleinsten Wert der Gruppe.",
            IsAggregate = true,
        };
        /// <summary>Die eingebaute Funktion <c>max</c>: Liefert den größten Wert der Gruppe.</summary>
        public static readonly FunctionDefinition Max = new()
        {
            Name = "max",
            Parameters = [AggregateValue("Der Wert, dessen Maximum gesucht wird.", DataType.Any)],
            ReturnTypeOf = c => ArgumentType(c) is var type and not AnyType ? type : null,
            Description = "Liefert den größten Wert der Gruppe.",
            IsAggregate = true,
        };
        /// <summary>Die eingebaute Funktion <c>dcount</c>: Zählt die verschiedenen Werte der Gruppe.</summary>
        public static readonly FunctionDefinition DistinctCount = new()
        {
            Name = "dcount",
            Parameters = [AggregateValue("Der Wert, dessen verschiedene Ausprägungen gezählt werden.", DataType.Any)],
            ReturnType = DataType.Long,
            Description = "Zählt die verschiedenen Werte der Gruppe. Leere Werte zählen nicht.",
            IsAggregate = true,
        };
        /// <summary>Die eingebaute Funktion <c>isnull</c>: Prüft, ob ein Wert <c>null</c> ist.</summary>
        public static readonly FunctionDefinition IsNull = new()
        {
            Name = "isnull",
            Parameters = [AnyValue("Der Wert, der geprüft wird.")],
            ReturnType = DataType.Bool,
            Description = "Prüft, ob ein Wert leer (null) ist.",
            Implementation = FunctionImplementation.Sync(i => Value(i) == null),
        };
        /// <summary>Die eingebaute Funktion <c>isnotnull</c>: Prüft, ob ein Wert nicht <c>null</c> ist.</summary>
        public static readonly FunctionDefinition IsNotNull = new()
        {
            Name = "isnotnull",
            Parameters = [AnyValue("Der Wert, der geprüft wird.")],
            ReturnType = DataType.Bool,
            Description = "Prüft, ob ein Wert nicht leer (null) ist.",
            Implementation = FunctionImplementation.Sync(i => Value(i) != null),
        };
        /// <summary>Die eingebaute Funktion <c>isempty</c>: Prüft, ob ein Text <c>null</c> oder leer ist.</summary>
        public static readonly FunctionDefinition IsEmpty = new()
        {
            Name = "isempty",
            Parameters = [Text("Der Text, der geprüft wird.", "value")],
            ReturnType = DataType.Bool,
            Description = "Prüft, ob ein Text null oder leer ist.",
            Implementation = FunctionImplementation.Sync(i => string.IsNullOrEmpty(i.Get<string>("value"))),
        };
        /// <summary>Die eingebaute Funktion <c>isnotempty</c>: Prüft, ob ein Text weder <c>null</c> noch leer ist.</summary>
        public static readonly FunctionDefinition IsNotEmpty = new()
        {
            Name = "isnotempty",
            Parameters = [Text("Der Text, der geprüft wird.", "value")],
            ReturnType = DataType.Bool,
            Description = "Prüft, ob ein Text weder null noch leer ist.",
            Implementation = FunctionImplementation.Sync(i => !string.IsNullOrEmpty(i.Get<string>("value"))),
        };
        /// <summary>Die eingebaute Funktion <c>coalesce</c>: Liefert den Wert oder, falls er <c>null</c> ist, den Ersatz.</summary>
        public static readonly FunctionDefinition Coalesce = new()
        {
            Name = "coalesce",
            Parameters = [
                new ParameterDefinition("value", DataType.Any, Description: "Der Wert, der bevorzugt wird."),
                new ParameterDefinition("otherwise", DataType.Any, Description: "Der Ersatz, falls der Wert null ist."),
            ],
            ReturnTypeOf = c => Unified(c, "value", "otherwise"),
            Description = "Liefert den Wert oder, falls er null ist, den Ersatz.",
            Implementation = FunctionImplementation.Sync(i => i.Arguments.GetValueOrDefault("value") ?? i.Arguments.GetValueOrDefault("otherwise")),
            Validate = c => SameType(c, "value", "otherwise"),
        };
        /// <summary>Die eingebaute Funktion <c>iff</c>: Wählt abhängig von einer Bedingung einen von zwei Werten.</summary>
        public static readonly FunctionDefinition Iff = new()
        {
            Name = "iff",
            Parameters = [
                new ParameterDefinition("condition", DataType.Bool, Description: "Die Bedingung."),
                new ParameterDefinition("then", DataType.Any, Description: "Der Wert, wenn die Bedingung zutrifft."),
                new ParameterDefinition("else", DataType.Any, Description: "Der Wert sonst, auch wenn die Bedingung null ist."),
            ],
            ReturnTypeOf = c => Unified(c, "then", "else"),
            Description = "Wählt abhängig von einer Bedingung einen von zwei Werten.",
            Implementation = FunctionImplementation.Sync(i => i.Arguments.GetValueOrDefault("condition") is true ? i.Arguments.GetValueOrDefault("then") : i.Arguments.GetValueOrDefault("else")),
            Validate = c => SameType(c, "then", "else"),
        };
        /// <summary>Die eingebaute Funktion <c>tolower</c>: Wandelt einen Text in Kleinbuchstaben um.</summary>
        public static readonly FunctionDefinition ToLower = new()
        {
            Name = "tolower",
            Parameters = [Text("Der Text, der umgewandelt wird.")],
            ReturnType = DataType.String,
            Description = "Wandelt einen Text in Kleinbuchstaben um.",
            Implementation = FunctionImplementation.Sync(i => i.Get<string>("text")?.ToLowerInvariant()),
        };
        /// <summary>Die eingebaute Funktion <c>toupper</c>: Wandelt einen Text in Großbuchstaben um.</summary>
        public static readonly FunctionDefinition ToUpper = new()
        {
            Name = "toupper",
            Parameters = [Text("Der Text, der umgewandelt wird.")],
            ReturnType = DataType.String,
            Description = "Wandelt einen Text in Großbuchstaben um.",
            Implementation = FunctionImplementation.Sync(i => i.Get<string>("text")?.ToUpperInvariant()),
        };
        /// <summary>Die eingebaute Funktion <c>trim</c>: Entfernt Leerzeichen am Anfang und Ende.</summary>
        public static readonly FunctionDefinition Trim = new()
        {
            Name = "trim",
            Parameters = [Text("Der Text, der gekürzt wird.")],
            ReturnType = DataType.String,
            Description = "Entfernt Leerzeichen am Anfang und Ende.",
            Implementation = FunctionImplementation.Sync(i => i.Get<string>("text")?.Trim(' ')),
        };
        /// <summary>Die eingebaute Funktion <c>replace</c>: Ersetzt alle Vorkommen eines Teils.</summary>
        public static readonly FunctionDefinition Replace = new()
        {
            Name = "replace",
            Parameters = [
                Text("Der Text, in dem ersetzt wird."),
                new ParameterDefinition("find", DataType.String, Description: "Der Teil, der ersetzt wird. Groß-/Kleinschreibung zählt."),
                new ParameterDefinition("with", DataType.String, Description: "Der neue Teil."),
            ],
            ReturnType = DataType.String,
            Description = "Ersetzt alle Vorkommen eines Teils.",
            Implementation = FunctionImplementation.Sync(ReplaceImplementation),
        };
        /// <summary>Die eingebaute Funktion <c>round</c>: Rundet kaufmännisch, 0,5 wird von der Null weg gerundet.</summary>
        public static readonly FunctionDefinition Round = new()
        {
            Name = "round",
            Parameters = [
                new ParameterDefinition("value", DataType.Decimal, Description: "Die Zahl, die gerundet wird."),
                new ParameterDefinition("digits", DataType.Long, IsRequired: false, Description: "Anzahl der Nachkommastellen, Standard 0. Negativ rundet auf Zehner, Hunderter usw."),
            ],
            ReturnTypeOf = c => NumericArgument(c),
            Description = "Rundet kaufmännisch (0,5 wird von der Null weg gerundet).",
            Implementation = FunctionImplementation.Sync(RoundImplementation),
        };
        /// <summary>Die eingebaute Funktion <c>abs</c>: Liefert den Betrag einer Zahl.</summary>
        public static readonly FunctionDefinition Abs = new()
        {
            Name = "abs",
            Parameters = [new ParameterDefinition("value", DataType.Decimal, Description: "Die Zahl.")],
            ReturnTypeOf = c => NumericArgument(c),
            Description = "Liefert den Betrag einer Zahl.",
            Implementation = FunctionImplementation.Sync(AbsImplementation),
        };
        /// <summary>Die eingebaute Funktion <c>tostring</c>: Wandelt einen Wert in Text um.</summary>
        public static readonly FunctionDefinition ToStringFunction = new()
        {
            Name = "tostring",
            Parameters = [AnyValue("Der Wert, der umgewandelt wird.")],
            ReturnType = DataType.String,
            Description = "Wandelt einen Wert in Text um.",
            Implementation = FunctionImplementation.Sync(i => Conversions.ToText(Value(i))),
            Validate = c => ArgumentType(c) == DataType.TimeSpan ? "tostring does not support timespan" : null,
        };
        /// <summary>Die eingebaute Funktion <c>tolong</c>: Wandelt einen Text oder eine Zahl in eine ganze Zahl um.</summary>
        public static readonly FunctionDefinition ToLong = new()
        {
            Name = "tolong",
            Parameters = [AnyValue("Der Wert, der umgewandelt wird.")],
            ReturnType = DataType.Long,
            Description = "Wandelt einen Text oder eine Zahl in eine ganze Zahl um. Nachkommastellen werden abgeschnitten wie bei einem C#-Cast, ungültiger Text ergibt null.",
            Implementation = FunctionImplementation.Sync(i => Conversions.ToLong(Value(i))),
            Validate = c => ArgumentType(c) is StringType or AnyType || Types.IsNumeric(ArgumentType(c)) ? null : $"tolong does not support {Types.GetDisplayName(ArgumentType(c))}",
        };
        /// <summary>Die eingebaute Funktion <c>todecimal</c>: Wandelt einen Text oder eine Zahl in eine Dezimalzahl um.</summary>
        public static readonly FunctionDefinition ToDecimal = new()
        {
            Name = "todecimal",
            Parameters = [AnyValue("Der Wert, der umgewandelt wird.")],
            ReturnType = DataType.Decimal,
            Description = "Wandelt einen Text oder eine Zahl in eine Dezimalzahl um. Ungültiger Text ergibt null.",
            Implementation = FunctionImplementation.Sync(i => Conversions.ToDecimal(Value(i))),
            Validate = c => ArgumentType(c) is StringType or AnyType || Types.IsNumeric(ArgumentType(c)) ? null : $"todecimal does not support {Types.GetDisplayName(ArgumentType(c))}",
        };
        /// <summary>Die eingebaute Funktion <c>toreal</c>: Wandelt einen Text oder eine Zahl in eine Gleitkommazahl um.</summary>
        public static readonly FunctionDefinition ToReal = new()
        {
            Name = "toreal",
            Parameters = [AnyValue("Der Wert, der umgewandelt wird.")],
            ReturnType = DataType.Real,
            Description = "Wandelt einen Text oder eine Zahl in eine Gleitkommazahl um. Ungültiger Text ergibt null.",
            Implementation = FunctionImplementation.Sync(i => Conversions.ToReal(Value(i))),
            Validate = c => ArgumentType(c) is StringType or AnyType || Types.IsNumeric(ArgumentType(c)) ? null : $"toreal does not support {Types.GetDisplayName(ArgumentType(c))}",
        };
        /// <summary>Alle eingebauten Funktionen einschließlich <see cref="DateFunctions.All"/>.</summary>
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
