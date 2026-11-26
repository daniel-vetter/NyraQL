namespace MyKusto
{
    public sealed record SqlQuery(string Sql, IReadOnlyList<object?> Parameters);
}
