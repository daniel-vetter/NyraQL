using System.Text;

namespace MyKusto
{
    /// <summary>Formatiert Skripte einheitlich.</summary>
    public static class CodeFormatter
    {
        private const string Indent = "  ";

        /// <summary>Formatiert ein Skript: jeder Pipe-Schritt auf einer eigenen Zeile, einheitliche Abstände, Kommentare bleiben erhalten.</summary>
        /// <returns>Das formatierte Skript oder <c>null</c>, wenn es Syntaxfehler enthält.</returns>
        public static string? Format(string code)
        {
            var document = Parser.Parse(code);
            var index = SyntaxIndex.Build(document);
            if (index.GetAll<SyntaxNode>().Any(node => node.Error != null))
                return null;

            var result = new StringBuilder();
            TokenNode? previous = null;
            foreach (var token in index.Tokens)
            {
                var lineBreak = false;
                foreach (var (comment, ownLine) in GetComments(token.LeadingTrivia))
                {
                    if (result.Length == 0)
                        result.Append(comment);
                    else if (ownLine)
                        result.Append('\n').Append(previous == null || token.Text.Length == 0 || IsTopLevelPipe(index, token) ? "" : Indent).Append(comment);
                    else
                        result.Append(' ').Append(comment);
                    lineBreak = true;
                }

                if (token.Text.Length == 0)
                    continue;

                var separator = previous == null ? "" : GetSeparator(index, previous, token);
                if (lineBreak && !separator.StartsWith('\n'))
                    separator = "\n" + (previous == null || IsTopLevelPipe(index, token) ? "" : Indent);
                result.Append(separator).Append(token.Text);
                previous = token;
            }
            return result.ToString();
        }

        private static IEnumerable<(string Comment, bool OwnLine)> GetComments(string trivia)
        {
            var position = 0;
            while ((position = trivia.IndexOf("//", position, StringComparison.Ordinal)) >= 0)
            {
                var end = trivia.IndexOf('\n', position);
                if (end < 0)
                    end = trivia.Length;
                yield return (trivia[position..end].TrimEnd('\r', ' ', '\t'), trivia[..position].Contains('\n'));
                position = end;
            }
        }

        private static string GetSeparator(SyntaxIndex index, TokenNode previous, TokenNode token)
        {
            if (IsTopLevelPipe(index, token) || index.GetParent(previous) is LetStatementNode let && let.Semicolon == previous)
                return "\n";
            if (token.Text is ")" or "," or ";" || previous.Text == "(")
                return "";

            var parent = index.GetParent(token);
            if (token.Text == ":" && parent is ArgumentNode)
                return "";
            if (token.Text == "(" && parent is FunctionCallExpressionNode or DateTimeLiteralExpressionNode)
                return "";
            if (index.GetParent(previous) is NegateExpressionNode negate && negate.MinusToken == previous)
                return "";
            return " ";
        }

        private static bool IsTopLevelPipe(SyntaxIndex index, TokenNode token) =>
            index.GetParent(token) is PipeExpressionNode pipe && pipe.Pipe == token
            && index.GetAncestors(pipe).All(node => node is PipeExpressionNode or LetStatementNode or DocumentNode);
    }
}
