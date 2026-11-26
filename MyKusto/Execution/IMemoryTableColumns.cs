namespace MyKusto
{
    public interface IMemoryTableColumns : IMemoryTable
    {
        IMemoryTableColumns AddColumn(string name, ScalarType type);
    }
}
