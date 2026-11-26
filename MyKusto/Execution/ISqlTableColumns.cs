namespace MyKusto
{
    public interface ISqlTableColumns : ISqlTable
    {
        ISqlTableColumns Column(string name, ScalarType type, string? sqlName = null, DateTimeStorage storage = DateTimeStorage.Utc, string? timeZone = null);
    }
}
