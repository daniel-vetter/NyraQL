namespace MyKusto
{
    public interface IMemoryTableColumns : IMemoryTable
    {
        IMemoryTableColumns Column(string name, ScalarType type);
    }
}
