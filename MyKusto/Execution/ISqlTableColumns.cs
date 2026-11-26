namespace MyKusto
{
    public interface ISqlTableColumns : ISqlTable
    {
        ISqlTableColumns AddColumn(string name, ScalarType type, string? sqlName = null, DateTimeStorage storage = DateTimeStorage.Utc, string? timeZone = null);
        ISqlTableColumns Global();
    }
}
