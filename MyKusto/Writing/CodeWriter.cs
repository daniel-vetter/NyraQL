using System.Text;

namespace MyKusto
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
            if (node is TokenNode token)
            {
                sb.Append(token.LeadingTrivia).Append(token.Text);
                return;
            }

            foreach (var child in node.GetChildren())
                Write(child, sb);
        }
    }
}
