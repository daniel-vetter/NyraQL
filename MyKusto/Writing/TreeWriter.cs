using System.Text;

namespace MyKusto
{
    public static class TreeWriter
    {
        public static string Write(SyntaxNode node)
        {
            var sb = new StringBuilder();
            Write(node, sb, 0);
            return sb.ToString();
        }
        private static void Write(SyntaxNode node, StringBuilder sb, int indent)
        {
            sb.Append(' ', indent * 2);
            if (node is TokenNode token)
            {
                AppendToken(sb, token, "");
                return;
            }

            sb.Append('(').Append(node.GetType().Name);
            AppendError(sb, node);
            foreach (var child in node.GetChildren())
            {
                if (child is TokenNode childToken)
                {
                    AppendToken(sb, childToken, " ");
                }
                else
                {
                    sb.Append('\n');
                    Write(child, sb, indent + 1);
                }
            }

            sb.Append(')');
        }
        private static void AppendToken(StringBuilder sb, TokenNode token, string separator)
        {
            foreach (var skipped in token.SkippedBefore)
            {
                AppendToken(sb, skipped, separator);
                separator = " ";
            }

            sb.Append(separator).Append(Quote(token.Text));
            AppendError(sb, token);
        }
        private static void AppendError(StringBuilder sb, SyntaxNode node)
        {
            if (node.Error != null)
                sb.Append(" !").Append(Quote(node.Error));
        }
        private static string Quote(string s)
        {
            const string q = "\"";
            return q + s.Replace("\\", "\\\\").Replace(q, "\\" + q) + q;
        }
    }
}
