using System.Globalization;

namespace MyKusto
{
    public static class ResultWriter
    {
        public static string Write(object? result) => result switch
        {
            TableData table => string.Join("\n", [WriteHeader(table), .. WriteRows(table)]),
            null => "(no result)",
            _ => $"({result.GetType().Name}) {result}",
        };

        public static string WriteHeader(TableData table) => string.Join(" | ", table.Columns.Select(c => c.Name));

        public static IEnumerable<string> WriteRows(TableData table) => table.Rows.Select(row => string.Join(" | ", row.Select(FormatValue)));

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
