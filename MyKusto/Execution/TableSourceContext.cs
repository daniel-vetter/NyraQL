namespace MyKusto
{
    public sealed record TableSourceContext(IReadOnlyDictionary<string, object?> Values, CancellationToken CancellationToken);
}
