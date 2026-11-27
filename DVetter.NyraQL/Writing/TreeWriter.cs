namespace DVetter.NyraQL
{
    public static class TreeWriter
    {
        public static string Write(SyntaxNode node)
        {
            return string.Concat(WriteSegments(node).Select(s => s.Text));
        }
        public static IReadOnlyList<TreeSegment> WriteSegments(SyntaxNode node)
        {
            var segments = new List<TreeSegment>();
            Write(node, segments, 0);
            return segments;
        }
        private static void Write(SyntaxNode node, List<TreeSegment> segments, int indent)
        {
            Append(segments, new string(' ', indent * 2), TreeSegmentKind.Punctuation);
            if (node is TokenNode token)
            {
                AppendToken(segments, token, "");
                return;
            }

            Append(segments, "(", TreeSegmentKind.Punctuation);
            Append(segments, node.GetType().Name, TreeSegmentKind.NodeName);
            AppendError(segments, node);
            foreach (var child in node.GetChildren())
            {
                if (child is TokenNode childToken)
                {
                    AppendToken(segments, childToken, " ");
                }
                else
                {
                    Append(segments, "\n", TreeSegmentKind.Punctuation);
                    Write(child, segments, indent + 1);
                }
            }

            Append(segments, ")", TreeSegmentKind.Punctuation);
        }
        private static void AppendToken(List<TreeSegment> segments, TokenNode token, string separator)
        {
            foreach (var skipped in token.SkippedBefore)
            {
                AppendToken(segments, skipped, separator);
                separator = " ";
            }

            Append(segments, separator, TreeSegmentKind.Punctuation);
            Append(segments, Quote(token.Text), TreeSegmentKind.Token);
            AppendError(segments, token);
        }
        private static void AppendError(List<TreeSegment> segments, SyntaxNode node)
        {
            if (node.Error != null)
                Append(segments, " !" + Quote(node.Error), TreeSegmentKind.Error);
        }
        private static void Append(List<TreeSegment> segments, string text, TreeSegmentKind kind)
        {
            if (text.Length == 0)
                return;

            if (segments.Count > 0 && segments[^1].Kind == kind)
                segments[^1] = segments[^1] with { Text = segments[^1].Text + text };
            else
                segments.Add(new TreeSegment(text, kind));
        }
        private static string Quote(string s)
        {
            const string q = "\"";
            return q + s.Replace("\\", "\\\\").Replace(q, "\\" + q) + q;
        }
    }
}
