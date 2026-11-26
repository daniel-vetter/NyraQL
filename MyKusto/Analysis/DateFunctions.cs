namespace MyKusto
{
    /// <summary>Die Definitionen der eingebauten Funktionen für Zeitpunkte.</summary>
    public static class DateFunctions
    {
        /// <summary>Der Bezugspunkt, an dem <see cref="Bin"/> Zeitpunkte ausrichtet: 1970-01-01.</summary>
        public static readonly DateTime BinOrigin = new(1970, 1, 1);

        /// <summary>Die eingebaute Funktion <c>bin</c>: Rundet einen Zeitpunkt oder eine Zahl auf ein Vielfaches der Klassenbreite ab.</summary>
        public static readonly FunctionDefinition Bin = new()
        {
            Name = "bin",
            Parameters = [
                new ParameterDefinition("value", DataType.Any, Description: "Der Zeitpunkt oder die Zahl, die abgerundet wird."),
                new ParameterDefinition("size", DataType.Any, Description: "Die Klassenbreite, z. B. 1d für Tage oder 100 für Hunderter."),
            ],
            ReturnTypeOf = c => (c.ArgumentTypes.GetValueOrDefault("value", DataType.Any), c.ArgumentTypes.GetValueOrDefault("size", DataType.Any)) switch
            {
                (DateTimeType, _) => DataType.DateTime,
                var (value, size) when Types.IsNumeric(value) && Types.IsNumeric(size) => Types.Unify(value, size)!,
                _ => null,
            },
            Description = "Rundet auf ein Vielfaches der Klassenbreite ab, z. B. für Zeitreihen: bin(value: bookedAt, size: 1d).",
            Implementation = FunctionImplementation.Sync(BinImplementation),
            Validate = c => (c.ArgumentTypes.GetValueOrDefault("value", DataType.Any), c.ArgumentTypes.GetValueOrDefault("size", DataType.Any)) switch
            {
                (AnyType, _) or (_, AnyType) => null,
                (DateTimeType, TimeSpanType) => null,
                var (value, size) when Types.IsNumeric(value) && Types.IsNumeric(size) => null,
                var (value, size) => $"bin expects a datetime with a timespan or a number with a number, got {Types.GetDisplayName(value)} and {Types.GetDisplayName(size)}",
            },
        };
        /// <summary>Die eingebaute Funktion <c>startofday</c>: Liefert den Beginn des Tages.</summary>
        public static readonly FunctionDefinition StartOfDay = Truncate("startofday", "Liefert den Beginn des Tages.", d => d.Date);
        /// <summary>Die eingebaute Funktion <c>startofweek</c>: Liefert den Beginn der Woche (Montag).</summary>
        public static readonly FunctionDefinition StartOfWeek = Truncate("startofweek", "Liefert den Beginn der Woche (Montag).", d => d.Date.AddDays(-(((int)d.DayOfWeek + 6) % 7)));
        /// <summary>Die eingebaute Funktion <c>startofmonth</c>: Liefert den Beginn des Monats.</summary>
        public static readonly FunctionDefinition StartOfMonth = Truncate("startofmonth", "Liefert den Beginn des Monats.", d => new DateTime(d.Year, d.Month, 1));
        /// <summary>Die eingebaute Funktion <c>startofyear</c>: Liefert den Beginn des Jahres.</summary>
        public static readonly FunctionDefinition StartOfYear = Truncate("startofyear", "Liefert den Beginn des Jahres.", d => new DateTime(d.Year, 1, 1));
        /// <summary>Die eingebaute Funktion <c>getyear</c>: Liefert das Jahr.</summary>
        public static readonly FunctionDefinition GetYear = Part("getyear", "Liefert das Jahr.", d => d.Year);
        /// <summary>Die eingebaute Funktion <c>getmonth</c>: Liefert den Monat (1 bis 12).</summary>
        public static readonly FunctionDefinition GetMonth = Part("getmonth", "Liefert den Monat (1 bis 12).", d => d.Month);
        /// <summary>Die eingebaute Funktion <c>dayofmonth</c>: Liefert den Tag im Monat (1 bis 31).</summary>
        public static readonly FunctionDefinition DayOfMonth = Part("dayofmonth", "Liefert den Tag im Monat (1 bis 31).", d => d.Day);
        /// <summary>Die eingebaute Funktion <c>format_datetime</c>: Formatiert einen Zeitpunkt als Text.</summary>
        public static readonly FunctionDefinition FormatDateTime = new()
        {
            Name = "format_datetime",
            Parameters = [
                new ParameterDefinition("value", DataType.DateTime, Description: "Der Zeitpunkt."),
                new ParameterDefinition("format", DataType.String, Description: "Das Format aus yyyy, MM, dd, HH, mm und ss, z. B. \"yyyy-MM\" oder \"dd.MM.yyyy HH:mm\"."),
            ],
            ReturnType = DataType.String,
            Description = "Formatiert einen Zeitpunkt als Text.",
            Implementation = FunctionImplementation.Sync(i => i.Arguments.GetValueOrDefault("value") is DateTime d && i.Get<string>("format") is { } format
                ? DateTimeFormat.Parse(format).Format(d)
                : null),
        };
        /// <summary>Alle eingebauten Funktionen für Zeitpunkte.</summary>
        public static readonly IReadOnlyList<FunctionDefinition> All = [Bin, StartOfDay, StartOfWeek, StartOfMonth, StartOfYear, GetYear, GetMonth, DayOfMonth, FormatDateTime];

        /// <summary>Liefert das Format eines Aufrufs von <c>format_datetime</c>, wenn es als Textkonstante angegeben ist, sonst <c>null</c>.</summary>
        public static string? GetConstantFormat(FunctionCallExpressionNode call) =>
            FunctionArguments.Resolve(call, FormatDateTime).FirstOrDefault(a => a.Name == "format").Value is StringLiteralExpressionNode literal
                ? Literals.Unescape(literal.Token.Text)
                : null;

        private static FunctionDefinition Truncate(string name, string description, Func<DateTime, DateTime> truncate) => new()
        {
            Name = name,
            Parameters = [new ParameterDefinition("value", DataType.DateTime, Description: "Der Zeitpunkt.")],
            ReturnType = DataType.DateTime,
            Description = description,
            Implementation = FunctionImplementation.Sync(i => i.Arguments.GetValueOrDefault("value") is DateTime d ? truncate(d) : null),
        };

        private static FunctionDefinition Part(string name, string description, Func<DateTime, int> part) => new()
        {
            Name = name,
            Parameters = [new ParameterDefinition("value", DataType.DateTime, Description: "Der Zeitpunkt.")],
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
