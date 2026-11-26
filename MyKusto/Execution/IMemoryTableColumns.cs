namespace MyKusto
{
    /// <summary>Spalten einer Speicher-Tabelle im Tabellen-Builder.</summary>
    public interface IMemoryTableColumns : ITable
    {
        /// <summary>Legt eine Spalte mit Name und Typ an.</summary>
        /// <exception cref="ArgumentException">Eine Spalte mit diesem Namen ist bereits definiert.</exception>
        IMemoryTableColumns Column(string name, ScalarType type);
    }
}
