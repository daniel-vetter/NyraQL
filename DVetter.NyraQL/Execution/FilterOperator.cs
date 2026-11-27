namespace DVetter.NyraQL
{
    /// <summary>The comparison of a <see cref="SourceFilter"/>.</summary>
    public enum FilterOperator
    {
        /// <summary><c>==</c>; a <c>null</c> value means the column is null.</summary>
        Equal,
        /// <summary><c>!=</c>; a <c>null</c> value means the column is not null.</summary>
        NotEqual,
        /// <summary><c>&lt;</c></summary>
        LessThan,
        /// <summary><c>&lt;=</c></summary>
        LessThanOrEqual,
        /// <summary><c>&gt;</c></summary>
        GreaterThan,
        /// <summary><c>&gt;=</c></summary>
        GreaterThanOrEqual,
        /// <summary><c>in (...)</c>; the allowed values are in <see cref="SourceFilter.Values"/>.</summary>
        In,
    }
}
