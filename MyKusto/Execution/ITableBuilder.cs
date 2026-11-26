namespace MyKusto
{
    public interface ITableBuilder
    {
        ISqlTableColumns Sql(string sql);
        IMemoryTableColumns Load(Func<TableSourceContext, TableStream> load);
        ITable Data(TableData data);
    }
}
