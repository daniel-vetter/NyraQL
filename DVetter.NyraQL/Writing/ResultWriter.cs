using System.Globalization;

namespace DVetter.NyraQL
{
    /// <summary>Writes results as plain text, for example for the console or tests.</summary>
    public static class ResultWriter
    {
        /// <summary>Writes a result: a table with a header and rows, otherwise the value with its type.</summary>
        public static string Write(object? result) => result switch
        {
            TableData table => string.Join("\n", [WriteHeader(table), .. WriteRows(table)]),
            null => "(no result)",
            _ => $"({result.GetType().Name}) {result}",
        };

        /// <summary>Writes the column names, separated by <c>|</c>.</summary>
        public static string WriteHeader(TableData table) => string.Join(" | ", table.Columns.Select(c => c.Name));

        /// <summary>Writes each row, with the values separated by <c>|</c>.</summary>
        public static IEnumerable<string> WriteRows(TableData table) => table.Rows.Select(row => string.Join(" | ", row.Select(FormatValue)));

        /// <summary>Formats a single value culture-independently; strings in quotes, <c>null</c> as <c>null</c>.</summary>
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
