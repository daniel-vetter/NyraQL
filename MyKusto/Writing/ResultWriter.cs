using System.Globalization;

namespace MyKusto
{
    /// <summary>Schreibt Ergebnisse als einfachen Text, etwa für Konsole oder Tests.</summary>
    public static class ResultWriter
    {
        /// <summary>Schreibt ein Ergebnis: eine Tabelle mit Kopfzeile und Zeilen, sonst den Wert mit seinem Typ.</summary>
        public static string Write(object? result) => result switch
        {
            TableData table => string.Join("\n", [WriteHeader(table), .. WriteRows(table)]),
            null => "(no result)",
            _ => $"({result.GetType().Name}) {result}",
        };

        /// <summary>Schreibt die Spaltennamen, getrennt durch <c>|</c>.</summary>
        public static string WriteHeader(TableData table) => string.Join(" | ", table.Columns.Select(c => c.Name));

        /// <summary>Schreibt jede Zeile, die Werte getrennt durch <c>|</c>.</summary>
        public static IEnumerable<string> WriteRows(TableData table) => table.Rows.Select(row => string.Join(" | ", row.Select(FormatValue)));

        /// <summary>Formatiert einen einzelnen Wert kulturunabhängig; Texte in Anführungszeichen, <c>null</c> als <c>null</c>.</summary>
        public static string FormatValue(object? value) => value switch
        {
            null => "null",
            string text => "\"" + text.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n") + "\"",
            decimal number => number.ToString("0.##########", CultureInfo.InvariantCulture),
            double number => number.ToString("0.######", CultureInfo.InvariantCulture),
            bool flag => flag ? "true" : "false",
            DateTime date => date.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString() ?? "",
        };
    }
}
