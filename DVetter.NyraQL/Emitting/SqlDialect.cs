namespace DVetter.NyraQL
{
    /// <summary>An SQL dialect into which the engine translates the database parts of a query.</summary>
    public abstract class SqlDialect
    {
        /// <summary>The dialect for PostgreSQL.</summary>
        public static readonly SqlDialect Postgres = new PostgresDialect();
        /// <summary>The dialect for SQLite with default settings.</summary>
        public static readonly SqlDialect Sqlite = new SqliteDialect();

        /// <summary>Detects the dialect from the connection type (Npgsql, Microsoft.Data.Sqlite or System.Data.SQLite).</summary>
        /// <exception cref="NotSupportedException">The connection type is unknown.</exception>
        public static SqlDialect Detect(System.Data.Common.DbConnection connection) => connection.GetType().FullName switch
        {
            "Npgsql.NpgsqlConnection" => Postgres,
            "Microsoft.Data.Sqlite.SqliteConnection" or "System.Data.SQLite.SQLiteConnection" => Sqlite,
            var other => throw new NotSupportedException($"The SQL dialect of '{other}' is unknown; use SqlDialect.Postgres or SqlDialect.Sqlite"),
        };

        /// <summary>The name of the dialect, for example for error messages.</summary>
        public abstract string Name { get; }
        internal abstract IReadOnlyDictionary<FunctionDefinition, Func<SqlCall, string>> Functions { get; }
        internal abstract string Collate { get; }
        internal bool CanTranslate(FunctionDefinition function) => Functions.ContainsKey(function);
        internal virtual bool CanTranslate(ExpressionNode expression) =>
            expression is not FunctionCallExpressionNode { Name.Text: "format_datetime" } call
            || DateFunctions.GetConstantFormat(call) is { } format && DateTimeFormat.TryParse(format, out _, out _);

        internal static string Quote(string text) => "'" + text.Replace("'", "''") + "'";
        internal abstract string ParameterReference(int number);
        internal virtual string? ParameterName(int number) => null;
        internal virtual object? ConvertValue(object? value) => value;
        internal abstract string Bool(bool value);
        internal abstract string Interval(TimeSpan value);
        internal abstract string Timestamp(DateTime value);
        internal abstract string ScanColumn(string column, ColumnMapping mapping);
        internal virtual string TypedNull(ScalarType type) => "NULL";
        internal abstract string NullSafeEquals(string left, string right);
        internal abstract string NullSafeNotEquals(string left, string right);
        internal abstract string Binary(BinaryExpressionNode binary, string left, string right, ScalarType leftType, ScalarType rightType);
        internal SqlQuery Emit(QueryPlan plan, SqlMapping mapping, IReadOnlyDictionary<FunctionDefinition, Func<SqlCall, string>>? functions = null) =>
            SqlEmitter.Emit(this, plan, mapping, functions ?? Functions);
        internal SqlQuery Emit(AnalysisContext context, SqlMapping mapping) => Emit(QueryPlanner.Build(context), mapping);
    }
}
