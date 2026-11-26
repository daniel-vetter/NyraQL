namespace MyKusto
{
    public interface IMemoryTableColumns : ITable
    {
        IMemoryTableColumns Column(string name, ScalarType type);
    }
}
