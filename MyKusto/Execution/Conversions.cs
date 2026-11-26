using System.Globalization;

namespace MyKusto
{
    public static class Conversions
    {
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
                    decimal number => (long)Math.Round(number, MidpointRounding.AwayFromZero),
                    double number => double.IsFinite(number) ? (long)Math.Round(number, MidpointRounding.ToEven) : throw new QueryRuntimeException("Value out of range"),
                    string text => long.TryParse(text.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var parsed)
                        ? parsed
                        : throw new QueryRuntimeException($"Invalid number '{text}'"),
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
                    string text => decimal.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
                        ? parsed
                        : throw new QueryRuntimeException($"Invalid number '{text}'"),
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
            string text => double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
                ? parsed
                : throw new QueryRuntimeException($"Invalid number '{text}'"),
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
