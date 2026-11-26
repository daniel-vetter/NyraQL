namespace MyKusto
{
    public partial class Parser
    {
        private readonly Reader _reader;

        private Parser(Reader reader)
        {
            _reader = reader;
        }

        public static QueryNode Parse(string code) => new Parser(new Reader(code)).ParseQuery();

        private QueryNode ParseQuery()
        {
            if (!TryParseExpression(out var expression))
                expression = ExpressionNode.CreateMissing("Expression expected");

            var skipped = new List<TokenNode>();
            TokenNode? endOfFile;
            while (!TryParseEndOfFile(out endOfFile))
            {
                var token = ParseAnyToken();
                skipped.Add(new TokenNode(token.LeadingTrivia, token.Text) { Error = "Unexpected token" });
            }

            return new QueryNode(expression, skipped, endOfFile);
        }
    }
}
