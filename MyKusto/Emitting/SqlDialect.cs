namespace MyKusto
{
    public abstract class SqlDialect
    {
        public static readonly SqlDialect Postgres = new PostgresDialect();
        public static readonly SqlDialect Sqlite = new SqliteDialect();

        public static SqlDialect Detect(System.Data.Common.DbConnection connection) => connection.GetType().FullName switch
        {
            "Npgsql.NpgsqlConnection" => Postgres,
            "Microsoft.Data.Sqlite.SqliteConnection" or "System.Data.SQLite.SQLiteConnection" => Sqlite,
            var other => throw new NotSupportedException($"The SQL dialect of '{other}' is unknown; use SqlDialect.Postgres or SqlDialect.Sqlite"),
        };

        public abstract string Name { get; }
        public abstract IReadOnlyDictionary<FunctionDefinition, Func<SqlCall, string>> Functions { get; }
        public abstract string Collate { get; }
        public bool CanTranslate(FunctionDefinition function) => Functions.ContainsKey(function);
        public virtual bool CanTranslate(ExpressionNode expression) =>
            expression is not FunctionCallExpressionNode { Name.Text: "format_datetime" } call
            || DateFunctions.GetConstantFormat(call) is { } format && DateTimeFormat.TryParse(format, out _, out _);

        public static string Quote(string text) => "'" + text.Replace("'", "''") + "'";
        public abstract string ParameterReference(int number);
        public virtual string? ParameterName(int number) => null;
        public virtual object? ConvertValue(object? value) => value;
        public abstract string Bool(bool value);
        public abstract string Interval(TimeSpan value);
        public abstract string Timestamp(DateTime value);
        public abstract string ScanColumn(string column, ColumnMapping mapping);
        public virtual string TypedNull(ScalarType type) => "NULL";
        public abstract string NullSafeEquals(string left, string right);
        public abstract string NullSafeNotEquals(string left, string right);
        public abstract string Binary(BinaryExpressionNode binary, string left, string right, ScalarType leftType, ScalarType rightType);
        public SqlQuery Emit(QueryPlan plan, SqlMapping mapping, IReadOnlyDictionary<FunctionDefinition, Func<SqlCall, string>>? functions = null) =>
            SqlEmitter.Emit(this, plan, mapping, functions ?? Functions);
        public SqlQuery Emit(AnalysisContext context, SqlMapping mapping) => Emit(QueryPlanner.Build(context), mapping);
    }
}
