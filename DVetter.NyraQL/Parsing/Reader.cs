namespace DVetter.NyraQL
{
    public class Reader
    {
        private readonly string _code;

        public Reader(string code)
        {
            _code = code;
        }

        public int Position { get; set; }
        public bool IsAtEnd => Position >= _code.Length;

        public char Peek(int offset = 0)
        {
            var index = Position + offset;
            return index < _code.Length ? _code[index] : '\0';
        }

        public char Read()
        {
            return Position < _code.Length ? _code[Position++] : '\0';
        }

        public string Substring(int start) => _code[start..Position];
    }
}
