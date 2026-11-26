using System.Globalization;
using System.Text;

namespace MyKusto
{
    public static class Literals
    {
        public static readonly IReadOnlyDictionary<string, long> TimeSpanUnits = new Dictionary<string, long>
        {
            ["d"] = TimeSpan.TicksPerDay,
            ["h"] = TimeSpan.TicksPerHour,
            ["m"] = TimeSpan.TicksPerMinute,
            ["s"] = TimeSpan.TicksPerSecond,
            ["ms"] = TimeSpan.TicksPerMillisecond,
        };
        private static readonly string[] DateTimeFormats =
        [
            "yyyy-MM-dd",
            "yyyy-MM-dd HH:mm",
            "yyyy-MM-dd HH:mm:ss",
            "yyyy-MM-dd HH:mm:ss.FFFFFFF",
            "yyyy-MM-ddTHH:mm",
            "yyyy-MM-ddTHH:mm:ss",
            "yyyy-MM-ddTHH:mm:ss.FFFFFFF",
        ];

        public static object ParseNumber(string text) => text.Contains('.')
            ? (object)decimal.Parse(text, CultureInfo.InvariantCulture)
            : (object)long.Parse(text, CultureInfo.InvariantCulture);

        public static TimeSpan ParseTimeSpan(string text)
        {
            var unitStart = text.Length;
            while (unitStart > 0 && char.IsLetter(text[unitStart - 1]))
                unitStart--;
            var value = decimal.Parse(text[..unitStart], CultureInfo.InvariantCulture);
            return TimeSpan.FromTicks((long)(value * TimeSpanUnits[text[unitStart..]]));
        }

        public static DateTime? ParseDateTime(string text) =>
            DateTime.TryParseExact(text, DateTimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var value) ? value : null;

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
