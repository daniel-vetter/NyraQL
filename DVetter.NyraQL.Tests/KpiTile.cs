using System.Globalization;

namespace DVetter.NyraQL.Tests
{
    public sealed record KpiTile(string Title, string? Subtitle, object? Value, string? Color)
    {
        public static KpiTile Create(TableData value, string title, string? subtitle, string? negative, string? positive)
        {
            var number = value.Rows.FirstOrDefault()?[0];
            var sign = number is IConvertible convertible and not string ? Math.Sign(convertible.ToDecimal(CultureInfo.InvariantCulture)) : 0;
            return new KpiTile(title, subtitle, number, sign < 0 ? negative : sign > 0 ? positive : null);
        }

        public override string ToString() =>
            $"{Title}{(Subtitle == null ? "" : $" ({Subtitle})")}: {ResultWriter.FormatValue(Value)}{(Color == null ? "" : $" [{Color}]")}";
    }
}
