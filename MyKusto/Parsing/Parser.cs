namespace MyKusto
{
    public partial class Parser
    {
        private readonly Reader _reader;

        private Parser(Reader reader)
        {
            _reader = reader;
        }

        public static DocumentNode Parse(string code) => new Parser(new Reader(code)).ParseDocument();

        private DocumentNode ParseDocument()
        {
            if (!TryParsePipeExpression(out var expression))
                expression = ParsePipes(ExpressionNode.CreateMissing("Expression expected"));

            var skipped = new List<TokenNode>();
            TokenNode? endOfFile;
            while (!TryParseEndOfFile(out endOfFile))
                skipped.Add(ParseUnexpectedToken());

            return new DocumentNode(expression, WithSkippedBefore(endOfFile, skipped));
        }
    }
}
