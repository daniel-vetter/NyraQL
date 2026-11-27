namespace MyKusto
{
    internal sealed record ScanRequest(IReadOnlyList<string> Columns, IReadOnlyList<SourceFilter> Filters);
}
