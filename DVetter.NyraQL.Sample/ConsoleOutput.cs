using Spectre.Console;

namespace DVetter.NyraQL.Sample
{
    internal static class ConsoleOutput
    {
        public static void WriteScript(LanguageService language, string code)
        {
            AnsiConsole.MarkupLine(ScriptHighlighter.ToMarkup(language, code));
            AnsiConsole.WriteLine();
        }

        public static void WriteSql(string? sql)
        {
            AnsiConsole.MarkupLine($"[grey]{Markup.Escape(sql ?? "(no SQL)")}[/]");
            AnsiConsole.WriteLine();
        }

        public static void WriteResult(QueryResult result)
        {
            if (!result.IsSuccess)
                WriteErrors(result);
            else if (result.Value is TableData data)
                WriteTable(data);
            else
                AnsiConsole.WriteLine(ResultWriter.FormatValue(result.Value));
        }

        private static void WriteErrors(QueryResult result)
        {
            foreach (var diagnostic in result.Diagnostics)
                AnsiConsole.MarkupLine($"[red]Position {diagnostic.Start}:[/] {Markup.Escape(diagnostic.Message)}");
            if (result.Diagnostics.Count == 0)
                AnsiConsole.MarkupLine($"[red]{Markup.Escape(result.Error ?? "")}[/]");
        }

        private static void WriteTable(TableData data)
        {
            var table = new Table().BorderColor(Color.Grey);
            foreach (var column in data.Columns)
                table.AddColumn(new TableColumn($"[bold deepskyblue1]{Markup.Escape(column.Name)}[/]") { Alignment = column.Type is LongType or DecimalType or RealType ? Justify.Right : Justify.Left });
            foreach (var row in data.Rows)
                table.AddRow(row.Select(FormatCell).ToArray());
            AnsiConsole.Write(table);
        }

        private static string FormatCell(object? value) => value switch
        {
            null => "[grey]null[/]",
            string text => Markup.Escape(text),
            long or decimal or double => $"[green]{Markup.Escape(ResultWriter.FormatValue(value))}[/]",
            _ => $"[lightsteelblue]{Markup.Escape(ResultWriter.FormatValue(value))}[/]",
        };
    }
}
