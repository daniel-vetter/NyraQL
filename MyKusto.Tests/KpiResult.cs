namespace MyKusto.Tests
{
    public sealed record KpiResult(IReadOnlyList<(string Name, object? Value)> Values)
    {
        public override string ToString() => string.Join(", ", Values.Select(v => $"{v.Name} = {ResultWriter.FormatValue(v.Value)}"));
    }
}
