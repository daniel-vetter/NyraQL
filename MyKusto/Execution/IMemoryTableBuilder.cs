namespace MyKusto
{
    public interface IMemoryTableBuilder
    {
        IMemoryTableColumns Load(Func<TableSourceContext, TableStream> load);
        IMemoryTable Data(TableData data);
    }
}
