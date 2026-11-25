namespace MyKusto
{
    public class Reader
    {
        private int _pos;
        private string _code;

        public Reader(string code)
        {
            _code = code;
        }

        public char Peek()
        {
            return _pos < _code.Length ? _code[_pos] : '\0';
        }

        public char Read()
        {
            return _pos < _code.Length ? _code[_pos++] : '\0';
        }
    }
}
