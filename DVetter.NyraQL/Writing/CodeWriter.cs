using System.Text;

namespace DVetter.NyraQL
{
    public static class CodeWriter
    {
        public static string Write(SyntaxNode node)
        {
            var sb = new StringBuilder();
            Write(node, sb);
            return sb.ToString();
        }
        private static void Write(SyntaxNode node, StringBuilder sb)
        {
            foreach (var child in node.GetChildren())
                Write(child, sb);

            if (node is TokenNode token)
                sb.Append(token.LeadingTrivia).Append(token.Text);
        }
    }
}
