using System.Globalization;
using System.Text;

namespace DVetter.NyraQL
{
    public sealed class DateTimeFormat
    {
        public static readonly IReadOnlyList<string> Fields = ["yyyy", "MM", "dd", "HH", "mm", "ss"];

        private DateTimeFormat(IReadOnlyList<(string Text, bool IsField)> parts)
        {
            Parts = parts;
        }

        public IReadOnlyList<(string Text, bool IsField)> Parts { get; }

        public static DateTimeFormat Parse(string format) =>
            TryParse(format, out var result, out var error) ? result : throw new QueryRuntimeException(error);

        public static bool TryParse(string format, out DateTimeFormat result, out string error)
        {
            var parts = new List<(string, bool)>();
            var literal = new StringBuilder();
            for (var i = 0; i < format.Length;)
            {
                if (!char.IsLetter(format[i]))
                {
                    literal.Append(format[i++]);
                    continue;
                }

                var end = i;
                while (end < format.Length && format[end] == format[i])
                    end++;
                var field = format[i..end];
                if (!Fields.Contains(field))
                {
                    result = new DateTimeFormat([]);
                    error = $"Unknown placeholder '{field}' in the date format; use {string.Join(", ", Fields)}";
                    return false;
                }
                if (literal.Length > 0)
                {
                    parts.Add((literal.ToString(), false));
                    literal.Clear();
                }
                parts.Add((field, true));
                i = end;
            }
            if (literal.Length > 0)
                parts.Add((literal.ToString(), false));

            result = new DateTimeFormat(parts);
            error = "";
            return true;
        }

        public string Format(DateTime value)
        {
            var result = new StringBuilder();
            foreach (var (text, isField) in Parts)
            {
                result.Append(!isField ? text : text switch
                {
                    "yyyy" => value.Year.ToString("D4", CultureInfo.InvariantCulture),
                    "MM" => value.Month.ToString("D2", CultureInfo.InvariantCulture),
                    "dd" => value.Day.ToString("D2", CultureInfo.InvariantCulture),
                    "HH" => value.Hour.ToString("D2", CultureInfo.InvariantCulture),
                    "mm" => value.Minute.ToString("D2", CultureInfo.InvariantCulture),
                    _ => value.Second.ToString("D2", CultureInfo.InvariantCulture),
                });
            }
            return result.ToString();
        }
    }
}
