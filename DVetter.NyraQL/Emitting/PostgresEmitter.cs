namespace DVetter.NyraQL
{
    internal static class PostgresEmitter
    {
        public static SqlQuery Emit(AnalysisContext context, SqlMapping mapping) => SqlDialect.Postgres.Emit(context, mapping);
        public static SqlQuery Emit(QueryPlan plan, SqlMapping mapping) => SqlDialect.Postgres.Emit(plan, mapping);
        public static bool CanTranslate(FunctionDefinition function) => SqlDialect.Postgres.CanTranslate(function);
    }
}
