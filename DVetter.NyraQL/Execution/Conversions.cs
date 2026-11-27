using System.Globalization;
using System.Text.RegularExpressions;

namespace DVetter.NyraQL
{
    public static class Conversions
    {
        public const string IntegerPattern = "^[+-]?[0-9]+$";
        public const string NumberPattern = "^[+-]?([0-9]+(\\.[0-9]*)?|\\.[0-9]+)([eE][+-]?[0-9]+)?$";

        private static readonly Regex IntegerText = new(IntegerPattern, RegexOptions.CultureInvariant);
        private static readonly Regex NumberText = new(NumberPattern, RegexOptions.CultureInvariant);

        public static string? ToText(object? value) => value switch
        {
            null => null,
            string text => text,
            bool flag => flag ? "true" : "false",
            DateTime date => date.ToString("yyyy-MM-dd HH:mm:ss.FFFFFF", CultureInfo.InvariantCulture).TrimEnd('.'),
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString(),
        };

        public static long? ToLong(object? value)
        {
            try
            {
                return value switch
                {
                    null => null,
                    long number => number,
                    decimal number => (long)decimal.Truncate(number),
                    double number => double.IsFinite(number) && Math.Truncate(number) is var whole && whole >= long.MinValue && whole < 9223372036854775808d
                        ? (long)whole
                        : throw new QueryRuntimeException("Value out of range"),
                    string text => IntegerText.IsMatch(text.Trim(' ')) && long.TryParse(text.Trim(' '), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var parsed)
                        ? parsed
                        : null,
                    _ => throw new QueryRuntimeException($"Cannot convert '{value}' to long"),
                };
            }
            catch (OverflowException e)
            {
                throw new QueryRuntimeException("Value out of range", e);
            }
        }

        public static decimal? ToDecimal(object? value)
        {
            try
            {
                return value switch
                {
                    null => null,
                    long number => number,
                    decimal number => number,
                    double number => double.IsFinite(number) ? (decimal)number : throw new QueryRuntimeException("Value out of range"),
                    string text => NumberText.IsMatch(text.Trim(' ')) && decimal.TryParse(text.Trim(' '), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
                        ? parsed
                        : null,
                    _ => throw new QueryRuntimeException($"Cannot convert '{value}' to decimal"),
                };
            }
            catch (OverflowException e)
            {
                throw new QueryRuntimeException("Value out of range", e);
            }
        }

        public static double? ToReal(object? value) => value switch
        {
            null => null,
            long number => number,
            decimal number => (double)number,
            double number => number,
            string text => NumberText.IsMatch(text.Trim(' ')) && double.TryParse(text.Trim(' '), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
                ? parsed
                : null,
            _ => throw new QueryRuntimeException($"Cannot convert '{value}' to real"),
        };

        public static decimal Round(decimal value, long digits)
        {
            try
            {
                if (digits >= 0)
                    return Math.Round(value, (int)Math.Min(digits, 28), MidpointRounding.AwayFromZero);

                var factor = (decimal)Math.Pow(10, Math.Min(-digits, 28));
                return Math.Round(value / factor, MidpointRounding.AwayFromZero) * factor;
            }
            catch (OverflowException e)
            {
                throw new QueryRuntimeException("Value out of range", e);
            }
        }
    }
}
