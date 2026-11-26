namespace MyKusto.Tests
{
    public sealed record KpiResult(IReadOnlyList<KpiTile> Tiles)
    {
        public override string ToString() => string.Join(" | ", Tiles);
    }
}
