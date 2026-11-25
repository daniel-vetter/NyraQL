namespace MyKusto
{
    public class Parser
    {
        private Reader _reader;
        public Parser(Reader reader)
        {
            _reader = reader;
        }

        internal bool TryParseExpression(out object expression)
        {
            throw new NotImplementedException();
        }
    }
}
