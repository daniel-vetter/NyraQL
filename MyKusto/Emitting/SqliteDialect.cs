using System.Globalization;

namespace MyKusto
{
    public sealed class SqliteDialect : SqlDialect
    {
        private const string RaiseError = "abs(-9223372036854775807 - 1)";

        private readonly bool _asciiCaseFolding;
        private readonly Dictionary<FunctionDefinition, Func<SqlCall, string>> _translations;

        public SqliteDialect(bool asciiCaseFolding = false)
        {
            _asciiCaseFolding = asciiCaseFolding;
            _translations = new Dictionary<FunctionDefinition, Func<SqlCall, string>>(ReferenceEqualityComparer.Instance)
            {
                [BuiltinFunctions.Strlen] = c => $"length({c["text"]})",
                [BuiltinFunctions.Substring] = Substring,
                [BuiltinFunctions.Now] = _ => "datetime('now')",
                [BuiltinFunctions.Ago] = c => $"datetime('now', printf('%+.3f seconds', -({c["value"]})))",
                [BuiltinFunctions.Count] = _ => "count(*)",
                [BuiltinFunctions.Sum] = c => $"sum({c["value"]})",
                [BuiltinFunctions.Avg] = c => $"avg({c["value"]})",
                [BuiltinFunctions.Min] = c => $"min({c["value"]})",
                [BuiltinFunctions.Max] = c => $"max({c["value"]})",
                [BuiltinFunctions.DistinctCount] = c => $"count(DISTINCT {c["value"]})",
                [BuiltinFunctions.IsNull] = c => $"({c["value"]} IS NULL)",
                [BuiltinFunctions.IsNotNull] = c => $"({c["value"]} IS NOT NULL)",
                [BuiltinFunctions.IsEmpty] = c => $"(coalesce({c["value"]}, '') = '')",
                [BuiltinFunctions.IsNotEmpty] = c => $"(coalesce({c["value"]}, '') <> '')",
                [BuiltinFunctions.Coalesce] = c => $"coalesce({c["value"]}, {c["otherwise"]})",
                [BuiltinFunctions.Iff] = c => $"(CASE WHEN {c["condition"]} THEN {c["then"]} ELSE {c["else"]} END)",
                [BuiltinFunctions.Trim] = c => $"trim({c["text"]}, ' ')",
                [BuiltinFunctions.Replace] = c => $"replace({c["text"]}, {c["find"]}, {c["with"]})",
                [BuiltinFunctions.Abs] = c => $"abs({c["value"]})",
                [DateFunctions.Bin] = Bin,
                [DateFunctions.StartOfDay] = c => $"datetime({c["value"]}, 'start of day')",
                [DateFunctions.StartOfWeek] = c => $"datetime({c["value"]}, 'start of day', '-6 days', 'weekday 1')",
                [DateFunctions.StartOfMonth] = c => $"datetime({c["value"]}, 'start of month')",
                [DateFunctions.StartOfYear] = c => $"datetime({c["value"]}, 'start of year')",
                [DateFunctions.FormatDateTime] = c => $"strftime({Quote(FormatPattern(c))}, {c["value"]})",
                [DateFunctions.GetYear] = c => $"CAST(strftime('%Y', {c["value"]}) AS INTEGER)",
                [DateFunctions.GetMonth] = c => $"CAST(strftime('%m', {c["value"]}) AS INTEGER)",
                [DateFunctions.DayOfMonth] = c => $"CAST(strftime('%d', {c["value"]}) AS INTEGER)",
            };
            if (asciiCaseFolding)
            {
                _translations[BuiltinFunctions.ToLower] = c => $"lower({c["text"]})";
                _translations[BuiltinFunctions.ToUpper] = c => $"upper({c["text"]})";
            }
        }

        public override string Name => "SQLite";
        public override IReadOnlyDictionary<FunctionDefinition, Func<SqlCall, string>> Functions => _translations;
        public override string Collate => "";
        public override string ParameterReference(int number) => "$p" + number.ToString(CultureInfo.InvariantCulture);
        public override string? ParameterName(int number) => ParameterReference(number);
        public override string Bool(bool value) => value ? "TRUE" : "FALSE";
        public override string NullSafeEquals(string left, string right) => $"({left} IS {right})";
        public override string NullSafeNotEquals(string left, string right) => $"({left} IS NOT {right})";

        public override string ScanColumn(string column, ColumnMapping mapping) => mapping.Storage switch
        {
            DateTimeStorage.Utc => column,
            DateTimeStorage.WithTimeZone => $"datetime({column})",
            DateTimeStorage.LocalTime => throw new NotSupportedException($"SQLite does not know time zones; store '{mapping.Name}' as UTC or with an offset"),
            _ => throw new ArgumentOutOfRangeException(nameof(mapping), mapping.Storage, "Unknown date storage"),
        };
        public override string Interval(TimeSpan value) => Seconds(value);
        public override string Timestamp(DateTime value) => $"'{FormatDateTime(value)}'";

        public override bool CanTranslate(ExpressionNode expression) =>
            base.CanTranslate(expression) && _asciiCaseFolding || base.CanTranslate(expression) && expression is not (CaseInsensitiveEqualsExpressionNode or CaseInsensitiveNotEqualsExpressionNode
                or ContainsExpressionNode or StartsWithExpressionNode or EndsWithExpressionNode or NotContainsExpressionNode or NotStartsWithExpressionNode or NotEndsWithExpressionNode);

        public override object? ConvertValue(object? value) => value switch
        {
            decimal number => (double)number,
            TimeSpan span => span.TotalSeconds,
            DateTime date => FormatDateTime(date),
            _ => value,
        };

        public override string Binary(BinaryExpressionNode binary, string left, string right, ScalarType leftType, ScalarType rightType) => (binary, leftType, rightType) switch
        {
            (AddExpressionNode, DateTimeType, _) => $"datetime({left}, printf('%+.3f seconds', {right}))",
            (SubtractExpressionNode, DateTimeType, DateTimeType) => $"(unixepoch({left}) - unixepoch({right}))",
            (SubtractExpressionNode, DateTimeType, _) => $"datetime({left}, printf('%+.3f seconds', -({right})))",
            (AddExpressionNode, StringType, _) => $"({left} || {right})",
            (AddExpressionNode, _, _) => $"({left} + {right})",
            (SubtractExpressionNode, _, _) => $"({left} - {right})",
            (MultiplyExpressionNode, _, _) => $"({left} * {right})",
            (DivideExpressionNode, _, _) => $"(CASE WHEN {right} = 0 THEN {RaiseError} ELSE {left} / {right} END)",
            (ModuloExpressionNode, LongType, LongType) => $"(CASE WHEN {right} = 0 THEN {RaiseError} ELSE {left} % {right} END)",
            (ModuloExpressionNode, _, _) => $"(CASE WHEN {right} = 0 THEN {RaiseError} ELSE {left} - {right} * CAST({left} / {right} AS INTEGER) END)",
            (EqualsExpressionNode, _, _) => $"({left} = {right})",
            (NotEqualsExpressionNode, _, _) => $"({left} <> {right})",
            (CaseInsensitiveEqualsExpressionNode, _, _) => $"(lower({left}) = lower({right}))",
            (CaseInsensitiveNotEqualsExpressionNode, _, _) => $"(lower({left}) <> lower({right}))",
            (LessThanExpressionNode, _, _) => $"({left} < {right})",
            (LessThanOrEqualExpressionNode, _, _) => $"({left} <= {right})",
            (GreaterThanExpressionNode, _, _) => $"({left} > {right})",
            (GreaterThanOrEqualExpressionNode, _, _) => $"({left} >= {right})",
            (ContainsExpressionNode, _, _) => $"(instr(lower({left}), lower({right})) > 0)",
            (StartsWithExpressionNode, _, _) => $"(substr(lower({left}), 1, length({right})) = lower({right}))",
            (EndsWithExpressionNode, _, _) => EndsWith(left, right),
            (NotContainsExpressionNode, _, _) => $"(instr(lower({left}), lower({right})) = 0)",
            (NotStartsWithExpressionNode, _, _) => $"(substr(lower({left}), 1, length({right})) <> lower({right}))",
            (NotEndsWithExpressionNode, _, _) => $"(NOT {EndsWith(left, right)})",
            (AndExpressionNode, _, _) => $"({left} AND {right})",
            (OrExpressionNode, _, _) => $"({left} OR {right})",
        };

        private static string FormatPattern(SqlCall call) => string.Concat(DateTimeFormat.Parse(call.Constant("format")!).Parts.Select(p => !p.IsField ? p.Text.Replace("%", "%%") : p.Text switch
        {
            "yyyy" => "%Y",
            "MM" => "%m",
            "dd" => "%d",
            "HH" => "%H",
            "mm" => "%M",
            _ => "%S",
        }));

        private static string EndsWith(string left, string right) =>
            $"(CASE WHEN length({right}) = 0 THEN (CASE WHEN {left} IS NULL THEN NULL ELSE TRUE END) ELSE substr(lower({left}), -length({right})) = lower({right}) END)";

        private static string Substring(SqlCall call)
        {
            var start = $"(({call["start"]}) + 1)";
            var from = $"max({start}, 1)";
            return call.Has("length")
                ? $"substr({call["text"]}, {from}, max(({call["length"]}) - ({from} - {start}), 0))"
                : $"substr({call["text"]}, {from})";
        }

        private static string Bin(SqlCall call)
        {
            var (value, size) = (call["value"], call["size"]);
            return (call.TypeOf("value"), call.TypeOf("size")) switch
            {
                (DateTimeType, _) => $"datetime({Floor($"unixepoch({value}) * 1.0 / ({size})")} * ({size}), 'unixepoch')",
                (LongType, LongType) => $"CAST({Floor($"CAST({value} AS REAL) / ({size})")} * ({size}) AS INTEGER)",
                _ => $"({Floor($"({value}) * 1.0 / ({size})")} * ({size}))",
            };
        }

        private static string Floor(string value) => $"(CAST({value} AS INTEGER) - (({value}) < CAST({value} AS INTEGER)))";

        private static string Seconds(TimeSpan value) =>
            (value.Ticks / (decimal)TimeSpan.TicksPerSecond).ToString(CultureInfo.InvariantCulture);

        private static string FormatDateTime(DateTime value) =>
            value.ToString("yyyy-MM-dd HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture).TrimEnd('.');
    }
}
