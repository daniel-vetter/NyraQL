namespace MyKusto
{
    public static class DateFunctions
    {
        public static readonly DateTime BinOrigin = new(1970, 1, 1);

        public static readonly FunctionDefinition Bin = new("bin",
        [
            new ParameterDefinition("value", ScalarType.Unknown, Description: "Der Zeitpunkt oder die Zahl, die abgerundet wird."),
            new ParameterDefinition("size", ScalarType.Unknown, Description: "Die Klassenbreite, z. B. 1d für Tage oder 100 für Hunderter."),
        ], c => (c.ArgumentTypes.GetValueOrDefault("value", ScalarType.Unknown), c.ArgumentTypes.GetValueOrDefault("size", ScalarType.Unknown)) switch
        {
            (ScalarType.DateTime, _) => DataType.DateTime,
            var (value, size) when Types.IsNumeric(value) && Types.IsNumeric(size) => new ScalarDataType(Types.Unify(value, size)!.Value),
            _ => null,
        },
            Description: "Rundet auf ein Vielfaches der Klassenbreite ab, z. B. für Zeitreihen: bin(value: bookedAt, size: 1d).",
            Implementation: FunctionImplementation.Sync(BinImplementation))
        {
            Validate = c => (c.ArgumentTypes.GetValueOrDefault("value", ScalarType.Unknown), c.ArgumentTypes.GetValueOrDefault("size", ScalarType.Unknown)) switch
            {
                (ScalarType.Unknown, _) or (_, ScalarType.Unknown) => null,
                (ScalarType.DateTime, ScalarType.TimeSpan) => null,
                var (value, size) when Types.IsNumeric(value) && Types.IsNumeric(size) => null,
                var (value, size) => $"bin expects a datetime with a timespan or a number with a number, got {Types.GetDisplayName(value)} and {Types.GetDisplayName(size)}",
            },
        };
        public static readonly FunctionDefinition StartOfDay = Truncate("startofday", "Liefert den Beginn des Tages.", d => d.Date);
        public static readonly FunctionDefinition StartOfWeek = Truncate("startofweek", "Liefert den Beginn der Woche (Montag).", d => d.Date.AddDays(-(((int)d.DayOfWeek + 6) % 7)));
        public static readonly FunctionDefinition StartOfMonth = Truncate("startofmonth", "Liefert den Beginn des Monats.", d => new DateTime(d.Year, d.Month, 1));
        public static readonly FunctionDefinition StartOfYear = Truncate("startofyear", "Liefert den Beginn des Jahres.", d => new DateTime(d.Year, 1, 1));
        public static readonly FunctionDefinition GetYear = Part("getyear", "Liefert das Jahr.", d => d.Year);
        public static readonly FunctionDefinition GetMonth = Part("getmonth", "Liefert den Monat (1 bis 12).", d => d.Month);
        public static readonly FunctionDefinition DayOfMonth = Part("dayofmonth", "Liefert den Tag im Monat (1 bis 31).", d => d.Day);
        public static readonly IReadOnlyList<FunctionDefinition> All = [Bin, StartOfDay, StartOfWeek, StartOfMonth, StartOfYear, GetYear, GetMonth, DayOfMonth];

        private static FunctionDefinition Truncate(string name, string description, Func<DateTime, DateTime> truncate) =>
            new(name, [new ParameterDefinition("value", ScalarType.DateTime, Description: "Der Zeitpunkt.")], DataType.DateTime,
                Description: description, Implementation: FunctionImplementation.Sync(i => i.Arguments.GetValueOrDefault("value") is DateTime d ? truncate(d) : null));

        private static FunctionDefinition Part(string name, string description, Func<DateTime, int> part) =>
            new(name, [new ParameterDefinition("value", ScalarType.DateTime, Description: "Der Zeitpunkt.")], DataType.Long,
                Description: description, Implementation: FunctionImplementation.Sync(i => i.Arguments.GetValueOrDefault("value") is DateTime d ? (long)part(d) : null));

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
