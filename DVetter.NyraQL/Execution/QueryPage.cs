namespace DVetter.NyraQL
{
    /// <summary>
    /// The part of a table result to load, for paging in the application. The script itself stays unchanged.
    /// Without a <c>sort</c> in the script, the database does not guarantee the same order for every page.
    /// </summary>
    /// <param name="Offset">The number of rows to skip; 0 for the first page.</param>
    /// <param name="Size">The number of rows of the page; at least 1.</param>
    public sealed record QueryPage(long Offset, int Size);
}
