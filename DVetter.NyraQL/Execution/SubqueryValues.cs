namespace DVetter.NyraQL
{
    public sealed class SubqueryValues
    {
        private readonly HashSet<object> _values = [];

        public bool SawNull { get; private set; }

        public void Add(object? value)
        {
            if (value == null)
                SawNull = true;
            else
                _values.Add(Normalize(value));
        }

        public bool Contains(object value) => _values.Contains(Normalize(value));

        private static object Normalize(object value) => value switch
        {
            long number => (decimal)number,
            double number when double.IsFinite(number) && Math.Abs(number) < 7.9e28 => (decimal)number,
            _ => value,
        };
    }
}
