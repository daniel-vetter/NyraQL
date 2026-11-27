namespace DVetter.NyraQL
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
            var lets = new List<LetStatementNode>();
            while (TryParseKeyword("let", out var letKeyword))
                lets.Add(ParseLetStatement(letKeyword));

            if (!TryParsePipeExpression(out var expression))
                expression = ParsePipes(ExpressionNode.CreateMissing("Expression expected"));

            var skipped = new List<TokenNode>();
            TokenNode? endOfFile;
            while (!TryParseEndOfFile(out endOfFile))
                skipped.Add(ParseUnexpectedToken());

            return new DocumentNode(lets, expression, WithSkippedBefore(endOfFile, skipped));
        }

        private LetStatementNode ParseLetStatement(TokenNode letKeyword)
        {
            if (!TryParseIdentifier(out var name))
                name = TokenNode.CreateMissing("Name expected after 'let'");
            var equalsToken = ParseExpectedToken("=", "'=' expected");
            if (!TryParsePipeExpression(out var expression))
                expression = ExpressionNode.CreateMissing("Expression expected");
            var semicolon = ParseExpectedToken(";", "';' expected");
            return new LetStatementNode(letKeyword, name, equalsToken, expression, semicolon);
        }
    }
}
