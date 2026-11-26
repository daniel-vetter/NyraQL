using System.Globalization;

namespace MyKusto
{
    /// <summary>Der SQL-Dialekt für PostgreSQL; verfügbar als <see cref="SqlDialect.Postgres"/>.</summary>
    public sealed class PostgresDialect : SqlDialect
    {
        private const string UtcNow = "(now() AT TIME ZONE 'UTC')";

        private static readonly Dictionary<FunctionDefinition, Func<SqlCall, string>> Translations = new(ReferenceEqualityComparer.Instance)
        {
            [BuiltinFunctions.Strlen] = SqlTemplate.Translation("length({text})"),
            [BuiltinFunctions.Substring] = c => c.Has("length")
                ? $"substr({c["text"]}, ({c["start"]}) + 1, {c["length"]})"
                : $"substr({c["text"]}, ({c["start"]}) + 1)",
            [BuiltinFunctions.Now] = _ => UtcNow,
            [BuiltinFunctions.Ago] = c => $"({UtcNow} - {c["value"]})",
            [BuiltinFunctions.Count] = _ => "count(*)",
            [BuiltinFunctions.Sum] = SqlTemplate.Translation("sum({value})"),
            [BuiltinFunctions.Avg] = SqlTemplate.Translation("avg({value})"),
            [BuiltinFunctions.Min] = c => $"min({c.Collated("value")})",
            [BuiltinFunctions.Max] = c => $"max({c.Collated("value")})",
            [BuiltinFunctions.DistinctCount] = SqlTemplate.Translation("count(DISTINCT {value})"),
            [BuiltinFunctions.IsNull] = SqlTemplate.Translation("({value} IS NULL)"),
            [BuiltinFunctions.IsNotNull] = SqlTemplate.Translation("({value} IS NOT NULL)"),
            [BuiltinFunctions.IsEmpty] = SqlTemplate.Translation("(coalesce({value}, '') = '')"),
            [BuiltinFunctions.IsNotEmpty] = SqlTemplate.Translation("(coalesce({value}, '') <> '')"),
            [BuiltinFunctions.Coalesce] = SqlTemplate.Translation("coalesce({value}, {otherwise})"),
            [BuiltinFunctions.Iff] = SqlTemplate.Translation("(CASE WHEN {condition} THEN {then} ELSE {else} END)"),
            [BuiltinFunctions.ToLower] = SqlTemplate.Translation("lower({text})"),
            [BuiltinFunctions.ToUpper] = SqlTemplate.Translation("upper({text})"),
            [BuiltinFunctions.Trim] = SqlTemplate.Translation("btrim({text}, ' ')"),
            [BuiltinFunctions.Replace] = SqlTemplate.Translation("replace({text}, {find}, {with})"),
            [BuiltinFunctions.Round] = c => c.TypeOf("value") switch
            {
                LongType => $"round(({c["value"]})::numeric, {c.Or("digits", "0")})::bigint",
                RealType => $"round(({c["value"]})::numeric, {c.Or("digits", "0")})::double precision",
                _ => $"round({c["value"]}, {c.Or("digits", "0")})",
            },
            [BuiltinFunctions.Abs] = SqlTemplate.Translation("abs({value})"),
            [BuiltinFunctions.ToStringFunction] = SqlTemplate.Translation("({value})::text"),
            [BuiltinFunctions.ToLong] = c => c.TypeOf("value") switch
            {
                StringType => $"(CASE WHEN btrim({c["value"]}) ~ {Quote(Conversions.IntegerPattern)} AND pg_input_is_valid(btrim({c["value"]}), 'bigint') THEN btrim({c["value"]}) END)::bigint",
                LongType => c["value"],
                _ => $"trunc({c["value"]})::bigint",
            },
            [BuiltinFunctions.ToDecimal] = c => c.TypeOf("value") == DataType.String ? ParseNumber(c, "numeric") : $"({c["value"]})::numeric",
            [BuiltinFunctions.ToReal] = c => c.TypeOf("value") == DataType.String ? ParseNumber(c, "double precision") : $"({c["value"]})::double precision",
            [DateFunctions.Bin] = c => c.TypeOf("value") switch
            {
                DateTimeType => $"date_bin({c["size"]}, {c["value"]}, TIMESTAMP '1970-01-01')",
                LongType when c.TypeOf("size") == DataType.Long => $"(floor(({c["value"]})::numeric / {c["size"]}) * {c["size"]})::bigint",
                RealType or LongType when c.TypeOf("size") == DataType.Real => $"(floor(({c["value"]})::double precision / {c["size"]}) * {c["size"]})",
                RealType => $"(floor({c["value"]} / ({c["size"]})::double precision) * ({c["size"]})::double precision)",
                _ => $"(floor({c["value"]} / {c["size"]}) * {c["size"]})",
            },
            [DateFunctions.StartOfDay] = SqlTemplate.Translation("date_trunc('day', {value})"),
            [DateFunctions.StartOfWeek] = SqlTemplate.Translation("date_trunc('week', {value})"),
            [DateFunctions.StartOfMonth] = SqlTemplate.Translation("date_trunc('month', {value})"),
            [DateFunctions.StartOfYear] = SqlTemplate.Translation("date_trunc('year', {value})"),
            [DateFunctions.FormatDateTime] = c => $"to_char({c["value"]}, {Quote(FormatPattern(c))})",
            [DateFunctions.GetYear] = SqlTemplate.Translation("extract(year from {value})::bigint"),
            [DateFunctions.GetMonth] = SqlTemplate.Translation("extract(month from {value})::bigint"),
            [DateFunctions.DayOfMonth] = SqlTemplate.Translation("extract(day from {value})::bigint"),
        };

        /// <inheritdoc/>
        public override string Name => "Postgres";
        internal override IReadOnlyDictionary<FunctionDefinition, Func<SqlCall, string>> Functions => Translations;
        internal override string Collate => " COLLATE \"C\"";
        internal override string ParameterReference(int number) => "$" + number.ToString(CultureInfo.InvariantCulture);
        private static string FormatPattern(SqlCall call) => string.Concat(DateTimeFormat.Parse(call.Constant("format")!).Parts.Select(p => !p.IsField ? "\"" + p.Text.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"" : p.Text switch
        {
            "yyyy" => "YYYY",
            "MM" => "MM",
            "dd" => "DD",
            "HH" => "HH24",
            "mm" => "MI",
            _ => "SS",
        }));

        private static string ParseNumber(SqlCall call, string type) =>
            $"(CASE WHEN btrim({call["value"]}) ~ {Quote(Conversions.NumberPattern)} THEN btrim({call["value"]}) END)::{type}";

        internal override string Bool(bool value) => value ? "TRUE" : "FALSE";
        internal override string NullSafeEquals(string left, string right) => $"({left} IS NOT DISTINCT FROM {right})";
        internal override string NullSafeNotEquals(string left, string right) => $"({left} IS DISTINCT FROM {right})";

        internal override string TypedNull(ScalarType type) => type switch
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

        internal override string ScanColumn(string column, ColumnMapping mapping) => mapping.Storage switch
        {
            DateTimeStorage.Utc => column,
            DateTimeStorage.WithTimeZone => $"({column} AT TIME ZONE 'UTC')",
            DateTimeStorage.LocalTime => $"(({column} AT TIME ZONE '{mapping.TimeZone!.Replace("'", "''")}') AT TIME ZONE 'UTC')",
            _ => throw new ArgumentOutOfRangeException(nameof(mapping), mapping.Storage, "Unknown date storage"),
        };

        internal override string Interval(TimeSpan value) =>
            $"INTERVAL '{(value.Ticks / (decimal)TimeSpan.TicksPerSecond).ToString(CultureInfo.InvariantCulture)} seconds'";

        internal override string Timestamp(DateTime value) =>
            $"TIMESTAMP '{value.ToString("yyyy-MM-dd HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture).TrimEnd('.')}'";

        internal override string Binary(BinaryExpressionNode binary, string left, string right, ScalarType leftType, ScalarType rightType) => binary switch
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
