namespace DVetter.NyraQL.Tests
{
    public sealed class PostgresFactAttribute : FactAttribute
    {
        public PostgresFactAttribute()
        {
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(PostgresTheoryAttribute.Variable)))
                Skip = $"Set {PostgresTheoryAttribute.Variable} to a Postgres connection string";
        }
    }
}
