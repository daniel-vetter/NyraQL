using System.Text;

namespace DVetter.NyraQL
{
    public sealed class SyntaxIndex
    {
        private readonly List<SyntaxNode> _nodes = [];
        private readonly List<TokenNode> _tokens = [];
        private readonly Dictionary<SyntaxNode, SyntaxNode> _parents = new(ReferenceEqualityComparer.Instance);
        private readonly Dictionary<SyntaxNode, TextSpan> _spans = new(ReferenceEqualityComparer.Instance);
        private readonly List<int> _lineStarts = [0];
        private readonly StringBuilder _text = new();

        private SyntaxIndex()
        {
        }

        public string Text { get; private set; } = "";
        public IReadOnlyList<TokenNode> Tokens => _tokens;

        public static SyntaxIndex Build(SyntaxNode root)
        {
            var index = new SyntaxIndex();
            index.Visit(root, null);
            index.Text = index._text.ToString();
            return index;
        }

        public IEnumerable<T> GetAll<T>() where T : SyntaxNode => _nodes.OfType<T>();
        public SyntaxNode? GetParent(SyntaxNode node) => _parents.GetValueOrDefault(node);
        public IEnumerable<SyntaxNode> GetAncestors(SyntaxNode node)
        {
            for (var parent = GetParent(node); parent != null; parent = GetParent(parent))
                yield return parent;
        }
        public TextSpan GetSpan(SyntaxNode node) => _spans[node];
        public bool TryGetSpan(SyntaxNode node, out TextSpan span) => _spans.TryGetValue(node, out span);
        public TokenNode? FindTokenAt(int position)
        {
            TokenNode? touching = null;
            foreach (var token in _tokens)
            {
                var span = _spans[token];
                if (span.Length == 0)
                    continue;
                if (span.Contains(position))
                    return token;
                if (span.End == position)
                    touching = token;
                if (span.Start > position)
                    break;
            }
            return touching;
        }
        public LinePosition GetLinePosition(int position)
        {
            var line = _lineStarts.BinarySearch(position);
            if (line < 0)
                line = ~line - 1;
            return new LinePosition(line, position - _lineStarts[line]);
        }
        public int GetPosition(LinePosition linePosition)
        {
            var line = Math.Clamp(linePosition.Line, 0, _lineStarts.Count - 1);
            return Math.Min(_lineStarts[line] + linePosition.Character, _text.Length);
        }

        private void Visit(SyntaxNode node, SyntaxNode? parent)
        {
            _nodes.Add(node);
            if (parent != null)
                _parents[node] = parent;

            int? start = null;
            foreach (var child in node.GetChildren())
            {
                Visit(child, node);
                start ??= _spans[child].Start;
            }

            if (node is TokenNode token)
            {
                Append(token.LeadingTrivia);
                var textStart = _text.Length;
                Append(token.Text);
                _tokens.Add(token);
                _spans[node] = new TextSpan(textStart, token.Text.Length);
                return;
            }

            var nodeStart = start ?? _text.Length;
            _spans[node] = new TextSpan(nodeStart, _text.Length - nodeStart);
        }

        private void Append(string text)
        {
            foreach (var c in text)
            {
                _text.Append(c);
                if (c == '\n')
                    _lineStarts.Add(_text.Length);
            }
        }
    }
}
