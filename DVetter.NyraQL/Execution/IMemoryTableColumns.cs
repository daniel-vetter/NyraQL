namespace DVetter.NyraQL
{
    /// <summary>Columns of an in-memory table in the table builder.</summary>
    public interface IMemoryTableColumns : ITable
    {
        /// <summary>Defines a column with name and type.</summary>
        /// <exception cref="ArgumentException">A column with this name is already defined.</exception>
        IMemoryTableColumns Column(string name, ScalarType type);
    }
}
