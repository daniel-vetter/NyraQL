using System.Globalization;

namespace MyKusto
{
    public sealed class PostgresDialect : SqlDialect
    {
        private const string UtcNow = "(now() AT TIME ZONE 'UTC')";

        private static readonly Dictionary<FunctionDefinition, Func<SqlCall, string>> Translations = new(ReferenceEqualityComparer.Instance)
        {
            [BuiltinFunctions.Strlen] = c => $"length({c["text"]})",
            [BuiltinFunctions.Substring] = c => c.Has("length")
                ? $"substr({c["text"]}, ({c["start"]}) + 1, {c["length"]})"
                : $"substr({c["text"]}, ({c["start"]}) + 1)",
            [BuiltinFunctions.Now] = _ => UtcNow,
            [BuiltinFunctions.Ago] = c => $"({UtcNow} - {c["value"]})",
            [BuiltinFunctions.Count] = _ => "count(*)",
            [BuiltinFunctions.Sum] = c => $"sum({c["value"]})",
            [BuiltinFunctions.Avg] = c => $"avg({c["value"]})",
            [BuiltinFunctions.Min] = c => $"min({c.Collated("value")})",
            [BuiltinFunctions.Max] = c => $"max({c.Collated("value")})",
            [BuiltinFunctions.DistinctCount] = c => $"count(DISTINCT {c["value"]})",
            [BuiltinFunctions.IsNull] = c => $"({c["value"]} IS NULL)",
            [BuiltinFunctions.IsNotNull] = c => $"({c["value"]} IS NOT NULL)",
            [BuiltinFunctions.IsEmpty] = c => $"(coalesce({c["value"]}, '') = '')",
            [BuiltinFunctions.IsNotEmpty] = c => $"(coalesce({c["value"]}, '') <> '')",
            [BuiltinFunctions.Coalesce] = c => $"coalesce({c["value"]}, {c["otherwise"]})",
            [BuiltinFunctions.Iff] = c => $"(CASE WHEN {c["condition"]} THEN {c["then"]} ELSE {c["else"]} END)",
            [BuiltinFunctions.ToLower] = c => $"lower({c["text"]})",
            [BuiltinFunctions.ToUpper] = c => $"upper({c["text"]})",
            [BuiltinFunctions.Trim] = c => $"btrim({c["text"]}, ' ')",
            [BuiltinFunctions.Replace] = c => $"replace({c["text"]}, {c["find"]}, {c["with"]})",
            [BuiltinFunctions.Round] = c => c.TypeOf("value") switch
            {
                LongType => $"round(({c["value"]})::numeric, {c.Or("digits", "0")})::bigint",
                RealType => $"round(({c["value"]})::numeric, {c.Or("digits", "0")})::double precision",
                _ => $"round({c["value"]}, {c.Or("digits", "0")})",
            },
            [BuiltinFunctions.Abs] = c => $"abs({c["value"]})",
            [BuiltinFunctions.ToStringFunction] = c => $"({c["value"]})::text",
            [BuiltinFunctions.ToLong] = c => c.TypeOf("value") == DataType.String ? $"btrim({c["value"]})::bigint" : $"({c["value"]})::bigint",
            [BuiltinFunctions.ToDecimal] = c => c.TypeOf("value") == DataType.String ? $"btrim({c["value"]})::numeric" : $"({c["value"]})::numeric",
            [BuiltinFunctions.ToReal] = c => c.TypeOf("value") == DataType.String ? $"btrim({c["value"]})::double precision" : $"({c["value"]})::double precision",
            [DateFunctions.Bin] = c => c.TypeOf("value") switch
            {
                DateTimeType => $"date_bin({c["size"]}, {c["value"]}, TIMESTAMP '1970-01-01')",
                LongType when c.TypeOf("size") == DataType.Long => $"(floor(({c["value"]})::numeric / {c["size"]}) * {c["size"]})::bigint",
                RealType or LongType when c.TypeOf("size") == DataType.Real => $"(floor(({c["value"]})::double precision / {c["size"]}) * {c["size"]})",
                RealType => $"(floor({c["value"]} / ({c["size"]})::double precision) * ({c["size"]})::double precision)",
                _ => $"(floor({c["value"]} / {c["size"]}) * {c["size"]})",
            },
            [DateFunctions.StartOfDay] = c => $"date_trunc('day', {c["value"]})",
            [DateFunctions.StartOfWeek] = c => $"date_trunc('week', {c["value"]})",
            [DateFunctions.StartOfMonth] = c => $"date_trunc('month', {c["value"]})",
            [DateFunctions.StartOfYear] = c => $"date_trunc('year', {c["value"]})",
            [DateFunctions.FormatDateTime] = c => $"to_char({c["value"]}, {Quote(FormatPattern(c))})",
            [DateFunctions.GetYear] = c => $"extract(year from {c["value"]})::bigint",
            [DateFunctions.GetMonth] = c => $"extract(month from {c["value"]})::bigint",
            [DateFunctions.DayOfMonth] = c => $"extract(day from {c["value"]})::bigint",
        };

        public override string Name => "Postgres";
        public override IReadOnlyDictionary<FunctionDefinition, Func<SqlCall, string>> Functions => Translations;
        public override string Collate => " COLLATE \"C\"";
        public override string ParameterReference(int number) => "$" + number.ToString(CultureInfo.InvariantCulture);
        private static string FormatPattern(SqlCall call) => string.Concat(DateTimeFormat.Parse(call.Constant("format")!).Parts.Select(p => !p.IsField ? "\"" + p.Text.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"" : p.Text switch
        {
            "yyyy" => "YYYY",
            "MM" => "MM",
            "dd" => "DD",
            "HH" => "HH24",
            "mm" => "MI",
            _ => "SS",
        }));

        public override string Bool(bool value) => value ? "TRUE" : "FALSE";
        public override string NullSafeEquals(string left, string right) => $"({left} IS NOT DISTINCT FROM {right})";
        public override string NullSafeNotEquals(string left, string right) => $"({left} IS DISTINCT FROM {right})";

        public override string TypedNull(ScalarType type) => type switch
        {
            StringType => "CAST(NULL AS text)",
            LongType => "CAST(NULL AS bigint)",
            DecimalType => "CAST(NULL AS numeric)",
            RealType => "CAST(NULL AS double precision)",
            BoolType => "CAST(NULL AS boolean)",
            DateTimeType => "CAST(NULL AS timestamp)",
            TimeSpanType => "CAST(NULL AS interval)",
            _ => "NULL",
        };

        public override string ScanColumn(string column, ColumnMapping mapping) => mapping.Storage switch
        {
            DateTimeStorage.Utc => column,
            DateTimeStorage.WithTimeZone => $"({column} AT TIME ZONE 'UTC')",
            DateTimeStorage.LocalTime => $"(({column} AT TIME ZONE '{mapping.TimeZone!.Replace("'", "''")}') AT TIME ZONE 'UTC')",
            _ => throw new ArgumentOutOfRangeException(nameof(mapping), mapping.Storage, "Unknown date storage"),
        };

        public override string Interval(TimeSpan value) =>
            $"INTERVAL '{(value.Ticks / (decimal)TimeSpan.TicksPerSecond).ToString(CultureInfo.InvariantCulture)} seconds'";

        public override string Timestamp(DateTime value) =>
            $"TIMESTAMP '{value.ToString("yyyy-MM-dd HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture).TrimEnd('.')}'";

        public override string Binary(BinaryExpressionNode binary, string left, string right, ScalarType leftType, ScalarType rightType) => binary switch
        {
            AddExpressionNode when leftType == DataType.String => $"({left} || {right})",
            AddExpressionNode => $"({left} + {right})",
            SubtractExpressionNode => $"({left} - {right})",
            MultiplyExpressionNode => $"({left} * {right})",
            DivideExpressionNode => $"({left} / {right})",
            ModuloExpressionNode => $"({left} % {right})",
            EqualsExpressionNode => $"({left} = {right})",
            NotEqualsExpressionNode => $"({left} <> {right})",
            CaseInsensitiveEqualsExpressionNode => $"(lower({left}) = lower({right}))",
            CaseInsensitiveNotEqualsExpressionNode => $"(lower({left}) <> lower({right}))",
            LessThanExpressionNode => $"({left} < {right})",
            LessThanOrEqualExpressionNode => $"({left} <= {right})",
            GreaterThanExpressionNode => $"({left} > {right})",
            GreaterThanOrEqualExpressionNode => $"({left} >= {right})",
            ContainsExpressionNode => $"(strpos(lower({left}), lower({right})) > 0)",
            StartsWithExpressionNode => $"starts_with(lower({left}), lower({right}))",
            EndsWithExpressionNode => $"(right(lower({left}), length({right})) = lower({right}))",
            NotContainsExpressionNode => $"(strpos(lower({left}), lower({right})) = 0)",
            NotStartsWithExpressionNode => $"(NOT starts_with(lower({left}), lower({right})))",
            NotEndsWithExpressionNode => $"(right(lower({left}), length({right})) <> lower({right}))",
            AndExpressionNode => $"({left} AND {right})",
            OrExpressionNode => $"({left} OR {right})",
        };
    }
}
