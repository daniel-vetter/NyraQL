using System.Globalization;

namespace MyKusto
{
    /// <summary>Der SQL-Dialekt für SQLite; mit Standardeinstellungen verfügbar als <see cref="SqlDialect.Sqlite"/>.</summary>
    public sealed class SqliteDialect : SqlDialect
    {
        private const string RaiseError = "abs(-9223372036854775807 - 1)";

        private readonly bool _asciiCaseFolding;
        private readonly Dictionary<FunctionDefinition, Func<SqlCall, string>> _translations;

        /// <summary>Erzeugt den SQLite-Dialekt.</summary>
        /// <param name="asciiCaseFolding">
        /// Ob <c>tolower</c>, <c>toupper</c> und die Textvergleiche ohne Beachtung der Groß-/Kleinschreibung in SQLite laufen dürfen.
        /// SQLite faltet dabei nur ASCII-Zeichen; ohne diese Einstellung laufen sie im Speicher.
        /// </param>
        public SqliteDialect(bool asciiCaseFolding = false)
        {
            _asciiCaseFolding = asciiCaseFolding;
            _translations = new Dictionary<FunctionDefinition, Func<SqlCall, string>>(ReferenceEqualityComparer.Instance)
            {
                [BuiltinFunctions.Strlen] = SqlTemplate.Translation("length({text})"),
                [BuiltinFunctions.Substring] = Substring,
                [BuiltinFunctions.Now] = _ => "datetime('now')",
                [BuiltinFunctions.Ago] = SqlTemplate.Translation("datetime('now', printf('%+.3f seconds', -({value})))"),
                [BuiltinFunctions.Count] = _ => "count(*)",
                [BuiltinFunctions.Sum] = SqlTemplate.Translation("sum({value})"),
                [BuiltinFunctions.Avg] = SqlTemplate.Translation("avg({value})"),
                [BuiltinFunctions.Min] = SqlTemplate.Translation("min({value})"),
                [BuiltinFunctions.Max] = SqlTemplate.Translation("max({value})"),
                [BuiltinFunctions.DistinctCount] = SqlTemplate.Translation("count(DISTINCT {value})"),
                [BuiltinFunctions.IsNull] = SqlTemplate.Translation("({value} IS NULL)"),
                [BuiltinFunctions.IsNotNull] = SqlTemplate.Translation("({value} IS NOT NULL)"),
                [BuiltinFunctions.IsEmpty] = SqlTemplate.Translation("(coalesce({value}, '') = '')"),
                [BuiltinFunctions.IsNotEmpty] = SqlTemplate.Translation("(coalesce({value}, '') <> '')"),
                [BuiltinFunctions.Coalesce] = SqlTemplate.Translation("coalesce({value}, {otherwise})"),
                [BuiltinFunctions.Iff] = SqlTemplate.Translation("(CASE WHEN {condition} THEN {then} ELSE {else} END)"),
                [BuiltinFunctions.Trim] = SqlTemplate.Translation("trim({text}, ' ')"),
                [BuiltinFunctions.Replace] = SqlTemplate.Translation("replace({text}, {find}, {with})"),
                [BuiltinFunctions.Abs] = SqlTemplate.Translation("abs({value})"),
                [DateFunctions.Bin] = Bin,
                [DateFunctions.StartOfDay] = SqlTemplate.Translation("datetime({value}, 'start of day')"),
                [DateFunctions.StartOfWeek] = SqlTemplate.Translation("datetime({value}, 'start of day', '-6 days', 'weekday 1')"),
                [DateFunctions.StartOfMonth] = SqlTemplate.Translation("datetime({value}, 'start of month')"),
                [DateFunctions.StartOfYear] = SqlTemplate.Translation("datetime({value}, 'start of year')"),
                [DateFunctions.FormatDateTime] = c => $"strftime({Quote(FormatPattern(c))}, {c["value"]})",
                [DateFunctions.GetYear] = SqlTemplate.Translation("CAST(strftime('%Y', {value}) AS INTEGER)"),
                [DateFunctions.GetMonth] = SqlTemplate.Translation("CAST(strftime('%m', {value}) AS INTEGER)"),
                [DateFunctions.DayOfMonth] = SqlTemplate.Translation("CAST(strftime('%d', {value}) AS INTEGER)"),
            };
            if (asciiCaseFolding)
            {
                _translations[BuiltinFunctions.ToLower] = SqlTemplate.Translation("lower({text})");
                _translations[BuiltinFunctions.ToUpper] = SqlTemplate.Translation("upper({text})");
            }
        }

        /// <inheritdoc/>
        public override string Name => "SQLite";
        internal override IReadOnlyDictionary<FunctionDefinition, Func<SqlCall, string>> Functions => _translations;
        internal override string Collate => "";
        internal override string ParameterReference(int number) => "$p" + number.ToString(CultureInfo.InvariantCulture);
        internal override string? ParameterName(int number) => ParameterReference(number);
        internal override string Bool(bool value) => value ? "TRUE" : "FALSE";
        internal override string NullSafeEquals(string left, string right) => $"({left} IS {right})";
        internal override string NullSafeNotEquals(string left, string right) => $"({left} IS NOT {right})";

        internal override string ScanColumn(string column, ColumnMapping mapping) => mapping.Storage switch
        {
            DateTimeStorage.Utc => column,
            DateTimeStorage.WithTimeZone => $"datetime({column})",
            DateTimeStorage.LocalTime => throw new NotSupportedException($"SQLite does not know time zones; store '{mapping.Name}' as UTC or with an offset"),
            _ => throw new ArgumentOutOfRangeException(nameof(mapping), mapping.Storage, "Unknown date storage"),
        };
        internal override string Interval(TimeSpan value) => Seconds(value);
        internal override string Timestamp(DateTime value) => $"'{FormatDateTime(value)}'";

        internal override bool CanTranslate(ExpressionNode expression) =>
            base.CanTranslate(expression) && _asciiCaseFolding || base.CanTranslate(expression) && expression is not (CaseInsensitiveEqualsExpressionNode or CaseInsensitiveNotEqualsExpressionNode
                or ContainsExpressionNode or StartsWithExpressionNode or EndsWithExpressionNode or NotContainsExpressionNode or NotStartsWithExpressionNode or NotEndsWithExpressionNode);

        internal override object? ConvertValue(object? value) => value switch
        {
            decimal number => (double)number,
            TimeSpan span => span.TotalSeconds,
            DateTime date => FormatDateTime(date),
            _ => value,
        };

        internal override string Binary(BinaryExpressionNode binary, string left, string right, ScalarType leftType, ScalarType rightType) => (binary, leftType, rightType) switch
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
