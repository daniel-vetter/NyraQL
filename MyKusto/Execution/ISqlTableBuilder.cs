namespace MyKusto
{
    public interface ISqlTableBuilder
    {
        ISqlTableColumns Sql(string sql);
        ISqlTableColumns Table(string table);
    }
}
