using System.Text;

namespace DVetter.NyraQL
{
    /// <summary>Definitions of the built-in functions.</summary>
    public static class BuiltinFunctions
    {
        /// <summary>The built-in function <c>strlen</c>: Returns the number of characters in a string.</summary>
        public static readonly FunctionDefinition Strlen = new()
        {
            Name = "strlen",
            Parameters = [
                new ParameterDefinition("text", DataType.String, Description: "The string whose length is measured."),
            ],
            ReturnType = DataType.Long,
            Description = "Returns the number of characters in a string.",
            Implementation = FunctionImplementation.Sync(StrlenImplementation),
        };
        /// <summary>The built-in function <c>substring</c>: Extracts part of a string.</summary>
        public static readonly FunctionDefinition Substring = new()
        {
            Name = "substring",
            Parameters = [
                new ParameterDefinition("text", DataType.String, Description: "The string to extract from."),
                new ParameterDefinition("start", DataType.Long, Description: "Position of the first character, starting at 0."),
                new ParameterDefinition("length", DataType.Long, IsRequired: false, Description: "Number of characters. If omitted, up to the end of the string."),
            ],
            ReturnType = DataType.String,
            Description = "Extracts part of a string.",
            Implementation = FunctionImplementation.Sync(SubstringImplementation),
        };
        /// <summary>The built-in function <c>now</c>: Returns the current point in time in UTC.</summary>
        public static readonly FunctionDefinition Now = new()
        {
            Name = "now",
            ReturnType = DataType.DateTime,
            Description = "Returns the current point in time in UTC.",
            Implementation = FunctionImplementation.Sync(_ => UtcNow()),
        };
        /// <summary>The built-in function <c>ago</c>: Returns the point in time that lies the given timespan before now (UTC).</summary>
        public static readonly FunctionDefinition Ago = new()
        {
            Name = "ago",
            Parameters = [
                new ParameterDefinition("value", DataType.TimeSpan, Description: "The timespan, e.g. 90d, 12h or 30m."),
            ],
            ReturnType = DataType.DateTime,
            Description = "Returns the point in time that lies the given timespan before now (UTC).",
            Implementation = FunctionImplementation.Sync(i => i.Arguments.GetValueOrDefault("value") is TimeSpan span ? UtcNow() - span : null),
        };
        /// <summary>The built-in function <c>count</c>: Counts the rows of the group.</summary>
        public static readonly FunctionDefinition Count = new()
        {
            Name = "count",
            ReturnType = DataType.Long,
            Description = "Counts the rows of the group.",
            IsAggregate = true,
        };
        /// <summary>The built-in function <c>sum</c>: Sums the values of the group.</summary>
        public static readonly FunctionDefinition Sum = new()
        {
            Name = "sum",
            Parameters = [AggregateValue("The number to sum.")],
            ReturnTypeOf = c => ArgumentType(c) is var type && Types.IsNumeric(type) ? type : null,
            Description = "Sums the values of the group. Null values are skipped.",
            IsAggregate = true,
        };
        /// <summary>The built-in function <c>avg</c>: Computes the average of the group.</summary>
        public static readonly FunctionDefinition Avg = new()
        {
            Name = "avg",
            Parameters = [AggregateValue("The number to average.")],
            ReturnTypeOf = c => ArgumentType(c) switch
            {
                RealType => DataType.Real,
                LongType or DecimalType => DataType.Decimal,
                _ => null,
            },
            Description = "Computes the average of the group. Null values are skipped.",
            IsAggregate = true,
        };
        /// <summary>The built-in function <c>min</c>: Returns the smallest value of the group.</summary>
        public static readonly FunctionDefinition Min = new()
        {
            Name = "min",
            Parameters = [AggregateValue("The value whose minimum is returned.", DataType.Any)],
            ReturnTypeOf = c => ArgumentType(c) is var type and not AnyType ? type : null,
            Description = "Returns the smallest value of the group.",
            IsAggregate = true,
        };
        /// <summary>The built-in function <c>max</c>: Returns the largest value of the group.</summary>
        public static readonly FunctionDefinition Max = new()
        {
            Name = "max",
            Parameters = [AggregateValue("The value whose maximum is returned.", DataType.Any)],
            ReturnTypeOf = c => ArgumentType(c) is var type and not AnyType ? type : null,
            Description = "Returns the largest value of the group.",
            IsAggregate = true,
        };
        /// <summary>The built-in function <c>dcount</c>: Counts the distinct values of the group.</summary>
        public static readonly FunctionDefinition DistinctCount = new()
        {
            Name = "dcount",
            Parameters = [AggregateValue("The value whose distinct values are counted.", DataType.Any)],
            ReturnType = DataType.Long,
            Description = "Counts the distinct values of the group. Null values are not counted.",
            IsAggregate = true,
        };
        /// <summary>The built-in function <c>isnull</c>: Checks whether a value is <c>null</c>.</summary>
        public static readonly FunctionDefinition IsNull = new()
        {
            Name = "isnull",
            Parameters = [AnyValue("The value to check.")],
            ReturnType = DataType.Bool,
            Description = "Checks whether a value is null.",
            Implementation = FunctionImplementation.Sync(i => Value(i) == null),
        };
        /// <summary>The built-in function <c>isnotnull</c>: Checks whether a value is not <c>null</c>.</summary>
        public static readonly FunctionDefinition IsNotNull = new()
        {
            Name = "isnotnull",
            Parameters = [AnyValue("The value to check.")],
            ReturnType = DataType.Bool,
            Description = "Checks whether a value is not null.",
            Implementation = FunctionImplementation.Sync(i => Value(i) != null),
        };
        /// <summary>The built-in function <c>isempty</c>: Checks whether a string is <c>null</c> or empty.</summary>
        public static readonly FunctionDefinition IsEmpty = new()
        {
            Name = "isempty",
            Parameters = [Text("The string to check.", "value")],
            ReturnType = DataType.Bool,
            Description = "Checks whether a string is null or empty.",
            Implementation = FunctionImplementation.Sync(i => string.IsNullOrEmpty(i.Get<string>("value"))),
        };
        /// <summary>The built-in function <c>isnotempty</c>: Checks whether a string is neither <c>null</c> nor empty.</summary>
        public static readonly FunctionDefinition IsNotEmpty = new()
        {
            Name = "isnotempty",
            Parameters = [Text("The string to check.", "value")],
            ReturnType = DataType.Bool,
            Description = "Checks whether a string is neither null nor empty.",
            Implementation = FunctionImplementation.Sync(i => !string.IsNullOrEmpty(i.Get<string>("value"))),
        };
        /// <summary>The built-in function <c>coalesce</c>: Returns the value or, if it is <c>null</c>, the fallback.</summary>
        public static readonly FunctionDefinition Coalesce = new()
        {
            Name = "coalesce",
            Parameters = [
                new ParameterDefinition("value", DataType.Any, Description: "The preferred value."),
                new ParameterDefinition("otherwise", DataType.Any, Description: "The fallback if the value is null."),
            ],
            ReturnTypeOf = c => Unified(c, "value", "otherwise"),
            Description = "Returns the value or, if it is null, the fallback.",
            Implementation = FunctionImplementation.Sync(i => i.Arguments.GetValueOrDefault("value") ?? i.Arguments.GetValueOrDefault("otherwise")),
            Validate = c => SameType(c, "value", "otherwise"),
        };
        /// <summary>The built-in function <c>iff</c>: Chooses one of two values depending on a condition.</summary>
        public static readonly FunctionDefinition Iff = new()
        {
            Name = "iff",
            Parameters = [
                new ParameterDefinition("condition", DataType.Bool, Description: "The condition."),
                new ParameterDefinition("then", DataType.Any, Description: "The value if the condition is true."),
                new ParameterDefinition("else", DataType.Any, Description: "The value otherwise, including when the condition is null."),
            ],
            ReturnTypeOf = c => Unified(c, "then", "else"),
            Description = "Chooses one of two values depending on a condition.",
            Implementation = FunctionImplementation.Sync(i => i.Arguments.GetValueOrDefault("condition") is true ? i.Arguments.GetValueOrDefault("then") : i.Arguments.GetValueOrDefault("else")),
            Validate = c => SameType(c, "then", "else"),
        };
        /// <summary>The built-in function <c>tolower</c>: Converts a string to lowercase.</summary>
        public static readonly FunctionDefinition ToLower = new()
        {
            Name = "tolower",
            Parameters = [Text("The string to convert.")],
            ReturnType = DataType.String,
            Description = "Converts a string to lowercase.",
            Implementation = FunctionImplementation.Sync(i => i.Get<string>("text")?.ToLowerInvariant()),
        };
        /// <summary>The built-in function <c>toupper</c>: Converts a string to uppercase.</summary>
        public static readonly FunctionDefinition ToUpper = new()
        {
            Name = "toupper",
            Parameters = [Text("The string to convert.")],
            ReturnType = DataType.String,
            Description = "Converts a string to uppercase.",
            Implementation = FunctionImplementation.Sync(i => i.Get<string>("text")?.ToUpperInvariant()),
        };
        /// <summary>The built-in function <c>trim</c>: Removes leading and trailing spaces.</summary>
        public static readonly FunctionDefinition Trim = new()
        {
            Name = "trim",
            Parameters = [Text("The string to trim.")],
            ReturnType = DataType.String,
            Description = "Removes leading and trailing spaces.",
            Implementation = FunctionImplementation.Sync(i => i.Get<string>("text")?.Trim(' ')),
        };
        /// <summary>The built-in function <c>replace</c>: Replaces all occurrences of a substring.</summary>
        public static readonly FunctionDefinition Replace = new()
        {
            Name = "replace",
            Parameters = [
                Text("The string in which to replace."),
                new ParameterDefinition("find", DataType.String, Description: "The substring to replace. Case-sensitive."),
                new ParameterDefinition("with", DataType.String, Description: "The replacement substring."),
            ],
            ReturnType = DataType.String,
            Description = "Replaces all occurrences of a substring.",
            Implementation = FunctionImplementation.Sync(ReplaceImplementation),
        };
        /// <summary>The built-in function <c>round</c>: Rounds to the nearest value; 0.5 is rounded away from zero.</summary>
        public static readonly FunctionDefinition Round = new()
        {
            Name = "round",
            Parameters = [
                new ParameterDefinition("value", DataType.Decimal, Description: "The number to round."),
                new ParameterDefinition("digits", DataType.Long, IsRequired: false, Description: "Number of decimal places, default 0. Negative values round to tens, hundreds and so on."),
            ],
            ReturnTypeOf = c => NumericArgument(c),
            Description = "Rounds to the nearest value (0.5 is rounded away from zero).",
            Implementation = FunctionImplementation.Sync(RoundImplementation),
        };
        /// <summary>The built-in function <c>abs</c>: Returns the absolute value of a number.</summary>
        public static readonly FunctionDefinition Abs = new()
        {
            Name = "abs",
            Parameters = [new ParameterDefinition("value", DataType.Decimal, Description: "The number.")],
            ReturnTypeOf = c => NumericArgument(c),
            Description = "Returns the absolute value of a number.",
            Implementation = FunctionImplementation.Sync(AbsImplementation),
        };
        /// <summary>The built-in function <c>tostring</c>: Converts a value to a string.</summary>
        public static readonly FunctionDefinition ToStringFunction = new()
        {
            Name = "tostring",
            Parameters = [AnyValue("The value to convert.")],
            ReturnType = DataType.String,
            Description = "Converts a value to a string.",
            Implementation = FunctionImplementation.Sync(i => Conversions.ToText(Value(i))),
            Validate = c => ArgumentType(c) == DataType.TimeSpan ? "tostring does not support timespan" : null,
        };
        /// <summary>The built-in function <c>tolong</c>: Converts a string or a number to an integer.</summary>
        public static readonly FunctionDefinition ToLong = new()
        {
            Name = "tolong",
            Parameters = [AnyValue("The value to convert.")],
            ReturnType = DataType.Long,
            Description = "Converts a string or a number to an integer. Decimal places are truncated as in a C# cast; invalid text yields null.",
            Implementation = FunctionImplementation.Sync(i => Conversions.ToLong(Value(i))),
            Validate = c => ArgumentType(c) is StringType or AnyType || Types.IsNumeric(ArgumentType(c)) ? null : $"tolong does not support {Types.GetDisplayName(ArgumentType(c))}",
        };
        /// <summary>The built-in function <c>todecimal</c>: Converts a string or a number to a decimal number.</summary>
        public static readonly FunctionDefinition ToDecimal = new()
        {
            Name = "todecimal",
            Parameters = [AnyValue("The value to convert.")],
            ReturnType = DataType.Decimal,
            Description = "Converts a string or a number to a decimal number. Invalid text yields null.",
            Implementation = FunctionImplementation.Sync(i => Conversions.ToDecimal(Value(i))),
            Validate = c => ArgumentType(c) is StringType or AnyType || Types.IsNumeric(ArgumentType(c)) ? null : $"todecimal does not support {Types.GetDisplayName(ArgumentType(c))}",
        };
        /// <summary>The built-in function <c>toreal</c>: Converts a string or a number to a floating-point number.</summary>
        public static readonly FunctionDefinition ToReal = new()
        {
            Name = "toreal",
            Parameters = [AnyValue("The value to convert.")],
            ReturnType = DataType.Real,
            Description = "Converts a string or a number to a floating-point number. Invalid text yields null.",
            Implementation = FunctionImplementation.Sync(i => Conversions.ToReal(Value(i))),
            Validate = c => ArgumentType(c) is StringType or AnyType || Types.IsNumeric(ArgumentType(c)) ? null : $"toreal does not support {Types.GetDisplayName(ArgumentType(c))}",
        };
        /// <summary>All built-in functions, including <see cref="DateFunctions.All"/>.</summary>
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
