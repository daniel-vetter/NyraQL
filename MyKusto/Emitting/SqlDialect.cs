namespace MyKusto
{
    /// <summary>Ein SQL-Dialekt, in den die Engine die Datenbank-Teile einer Abfrage übersetzt.</summary>
    public abstract class SqlDialect
    {
        /// <summary>Der Dialekt für PostgreSQL.</summary>
        public static readonly SqlDialect Postgres = new PostgresDialect();
        /// <summary>Der Dialekt für SQLite mit Standardeinstellungen.</summary>
        public static readonly SqlDialect Sqlite = new SqliteDialect();

        /// <summary>Erkennt den Dialekt am Typ der Verbindung (Npgsql, Microsoft.Data.Sqlite oder System.Data.SQLite).</summary>
        /// <exception cref="NotSupportedException">Der Typ der Verbindung ist unbekannt.</exception>
        public static SqlDialect Detect(System.Data.Common.DbConnection connection) => connection.GetType().FullName switch
        {
            "Npgsql.NpgsqlConnection" => Postgres,
            "Microsoft.Data.Sqlite.SqliteConnection" or "System.Data.SQLite.SQLiteConnection" => Sqlite,
            var other => throw new NotSupportedException($"The SQL dialect of '{other}' is unknown; use SqlDialect.Postgres or SqlDialect.Sqlite"),
        };

        /// <summary>Der Name des Dialekts, etwa für Fehlermeldungen.</summary>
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
