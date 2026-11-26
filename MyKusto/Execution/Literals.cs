using System.Globalization;
using System.Text;

namespace MyKusto
{
    public static class Literals
    {
        public static object ParseNumber(string text) => text.Contains('.')
            ? (object)decimal.Parse(text, CultureInfo.InvariantCulture)
            : (object)long.Parse(text, CultureInfo.InvariantCulture);

        public static string Unescape(string literal)
        {
            var sb = new StringBuilder();
            var end = literal.Length > 1 && literal[^1] == literal[0] ? literal.Length - 1 : literal.Length;
            for (var i = 1; i < end; i++)
            {
                var c = literal[i];
                if (c == '\\' && i + 1 < end)
                {
                    c = literal[++i] switch
                    {
                        'n' => '\n',
                        't' => '\t',
                        'r' => '\r',
                        var other => other,
                    };
                }
                sb.Append(c);
            }
            return sb.ToString();
        }
    }
}
