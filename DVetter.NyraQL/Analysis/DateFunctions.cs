namespace DVetter.NyraQL
{
    /// <summary>Definitions of the built-in functions for datetimes.</summary>
    public static class DateFunctions
    {
        /// <summary>The reference point to which <see cref="Bin"/> aligns datetimes: 1970-01-01.</summary>
        public static readonly DateTime BinOrigin = new(1970, 1, 1);

        /// <summary>The built-in function <c>bin</c>: Rounds a datetime or a number down to a multiple of the bin size.</summary>
        public static readonly FunctionDefinition Bin = new()
        {
            Name = "bin",
            Parameters = [
                new ParameterDefinition("value", DataType.Any, Description: "The datetime or number to round down."),
                new ParameterDefinition("size", DataType.Any, Description: "The bin size, e.g. 1d for days or 100 for hundreds."),
            ],
            ReturnTypeOf = c => (c.ArgumentTypes.GetValueOrDefault("value", DataType.Any), c.ArgumentTypes.GetValueOrDefault("size", DataType.Any)) switch
            {
                (DateTimeType, _) => DataType.DateTime,
                var (value, size) when Types.IsNumeric(value) && Types.IsNumeric(size) => Types.Unify(value, size)!,
                _ => null,
            },
            Description = "Rounds down to a multiple of the bin size, e.g. for time series: bin(value: bookedAt, size: 1d).",
            Implementation = FunctionImplementation.Sync(BinImplementation),
            Validate = c => (c.ArgumentTypes.GetValueOrDefault("value", DataType.Any), c.ArgumentTypes.GetValueOrDefault("size", DataType.Any)) switch
            {
                (AnyType, _) or (_, AnyType) => null,
                (DateTimeType, TimeSpanType) => null,
                var (value, size) when Types.IsNumeric(value) && Types.IsNumeric(size) => null,
                var (value, size) => $"bin expects a datetime with a timespan or a number with a number, got {Types.GetDisplayName(value)} and {Types.GetDisplayName(size)}",
            },
        };
        /// <summary>The built-in function <c>startofday</c>: Returns the start of the day.</summary>
        public static readonly FunctionDefinition StartOfDay = Truncate("startofday", "Returns the start of the day.", d => d.Date);
        /// <summary>The built-in function <c>startofweek</c>: Returns the start of the week (Monday).</summary>
        public static readonly FunctionDefinition StartOfWeek = Truncate("startofweek", "Returns the start of the week (Monday).", d => d.Date.AddDays(-(((int)d.DayOfWeek + 6) % 7)));
        /// <summary>The built-in function <c>startofmonth</c>: Returns the start of the month.</summary>
        public static readonly FunctionDefinition StartOfMonth = Truncate("startofmonth", "Returns the start of the month.", d => new DateTime(d.Year, d.Month, 1));
        /// <summary>The built-in function <c>startofyear</c>: Returns the start of the year.</summary>
        public static readonly FunctionDefinition StartOfYear = Truncate("startofyear", "Returns the start of the year.", d => new DateTime(d.Year, 1, 1));
        /// <summary>The built-in function <c>getyear</c>: Returns the year.</summary>
        public static readonly FunctionDefinition GetYear = Part("getyear", "Returns the year.", d => d.Year);
        /// <summary>The built-in function <c>getmonth</c>: Returns the month (1 to 12).</summary>
        public static readonly FunctionDefinition GetMonth = Part("getmonth", "Returns the month (1 to 12).", d => d.Month);
        /// <summary>The built-in function <c>dayofmonth</c>: Returns the day of the month (1 to 31).</summary>
        public static readonly FunctionDefinition DayOfMonth = Part("dayofmonth", "Returns the day of the month (1 to 31).", d => d.Day);
        /// <summary>The built-in function <c>format_datetime</c>: Formats a datetime as a string.</summary>
        public static readonly FunctionDefinition FormatDateTime = new()
        {
            Name = "format_datetime",
            Parameters = [
                new ParameterDefinition("value", DataType.DateTime, Description: "The datetime."),
                new ParameterDefinition("format", DataType.String, Description: "The format, built from yyyy, MM, dd, HH, mm and ss, e.g. \"yyyy-MM\" or \"dd.MM.yyyy HH:mm\"."),
            ],
            ReturnType = DataType.String,
            Description = "Formats a datetime as a string.",
            Implementation = FunctionImplementation.Sync(i => i.Arguments.GetValueOrDefault("value") is DateTime d && i.Get<string>("format") is { } format
                ? DateTimeFormat.Parse(format).Format(d)
                : null),
        };
        /// <summary>All built-in functions for datetimes.</summary>
        public static readonly IReadOnlyList<FunctionDefinition> All = [Bin, StartOfDay, StartOfWeek, StartOfMonth, StartOfYear, GetYear, GetMonth, DayOfMonth, FormatDateTime];

        /// <summary>Returns the format of a <c>format_datetime</c> call if it is given as a string constant; otherwise <c>null</c>.</summary>
        public static string? GetConstantFormat(FunctionCallExpressionNode call) =>
            FunctionArguments.Resolve(call, FormatDateTime).FirstOrDefault(a => a.Name == "format").Value is StringLiteralExpressionNode literal
                ? Literals.Unescape(literal.Token.Text)
                : null;

        private static FunctionDefinition Truncate(string name, string description, Func<DateTime, DateTime> truncate) => new()
        {
            Name = name,
            Parameters = [new ParameterDefinition("value", DataType.DateTime, Description: "The datetime.")],
            ReturnType = DataType.DateTime,
            Description = description,
            Implementation = FunctionImplementation.Sync(i => i.Arguments.GetValueOrDefault("value") is DateTime d ? truncate(d) : null),
        };

        private static FunctionDefinition Part(string name, string description, Func<DateTime, int> part) => new()
        {
            Name = name,
            Parameters = [new ParameterDefinition("value", DataType.DateTime, Description: "The datetime.")],
            ReturnType = DataType.Long,
            Description = description,
            Implementation = FunctionImplementation.Sync(i => i.Arguments.GetValueOrDefault("value") is DateTime d ? (long)part(d) : null),
        };

        private static object? BinImplementation(FunctionInvocation invocation)
        {
            var value = invocation.Arguments.GetValueOrDefault("value");
            var size = invocation.Arguments.GetValueOrDefault("size");
            if (value == null || size == null)
                return null;

            try
            {
                switch (value, size)
                {
                    case (DateTime date, TimeSpan span):
                        if (span <= TimeSpan.Zero)
                            throw new QueryRuntimeException("bin size must be greater than zero");
                        var offset = (date - BinOrigin).Ticks;
                        var bins = offset / span.Ticks - (offset % span.Ticks < 0 ? 1 : 0);
                        return BinOrigin.AddTicks(bins * span.Ticks);
                    case (double number, _):
                        var realSize = Conversions.ToReal(size)!.Value;
                        return realSize == 0 ? throw new QueryRuntimeException("division by zero") : Math.Floor(number / realSize) * realSize;
                    case (_, double):
                        var otherSize = Conversions.ToReal(size)!.Value;
                        return otherSize == 0 ? throw new QueryRuntimeException("division by zero") : Math.Floor(Conversions.ToReal(value)!.Value / otherSize) * otherSize;
                    default:
                        var decimalSize = Conversions.ToDecimal(size)!.Value;
                        if (decimalSize == 0)
                            throw new QueryRuntimeException("division by zero");
                        var result = Math.Floor(Conversions.ToDecimal(value)!.Value / decimalSize) * decimalSize;
                        return value is long && size is long ? (object)(long)result : result;
                }
            }
            catch (Exception e) when (e is OverflowException or ArgumentOutOfRangeException)
            {
                throw new QueryRuntimeException("Value out of range", e);
            }
        }
    }
}
