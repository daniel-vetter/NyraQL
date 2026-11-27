namespace DVetter.NyraQL
{
    public sealed class KeyComparer : IEqualityComparer<object?[]>
    {
        public static readonly KeyComparer Instance = new();

        public static object? Normalize(object? value) => value is long number ? (decimal)number : value;

        public bool Equals(object?[]? x, object?[]? y) => x != null && y != null && x.Select(Normalize).SequenceEqual(y.Select(Normalize));

        public int GetHashCode(object?[] key)
        {
            var hash = new HashCode();
            foreach (var value in key)
                hash.Add(Normalize(value));
            return hash.ToHashCode();
        }
    }
}
