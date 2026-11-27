using System.Text;
using Spectre.Console;

namespace DVetter.NyraQL.Sample
{
    public static class ScriptHighlighter
    {
        public static string ToMarkup(LanguageService language, string code)
        {
            var result = new StringBuilder();
            var position = 0;
            foreach (var token in language.GetSemanticTokens(code).OrderBy(t => t.Start))
            {
                if (token.Start < position)
                    continue;
                result.Append(Markup.Escape(code[position..token.Start]));
                result.Append($"[{Color(token.Kind)}]{Markup.Escape(code.Substring(token.Start, token.Length))}[/]");
                position = token.Start + token.Length;
            }
            result.Append(Markup.Escape(code[position..]));
            return result.ToString();
        }

        private static string Color(SemanticTokenKind kind) => kind switch
        {
            SemanticTokenKind.Table => "bold mediumpurple",
            SemanticTokenKind.Column => "deepskyblue1",
            SemanticTokenKind.Function => "orange1",
            SemanticTokenKind.Parameter => "italic grey",
            SemanticTokenKind.Keyword => "indianred1",
            SemanticTokenKind.Operator => "grey",
            SemanticTokenKind.String => "lightsteelblue",
            SemanticTokenKind.Number => "green",
            SemanticTokenKind.Comment => "italic grey50",
            _ => "default",
        };
    }
}
