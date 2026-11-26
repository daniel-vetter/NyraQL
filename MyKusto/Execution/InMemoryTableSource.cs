namespace MyKusto
{
    public sealed class InMemoryTableSource : TableSource
    {
        private readonly Func<TableSourceContext, TableStream> _load;

        public InMemoryTableSource(Func<TableSourceContext, TableStream> load)
        {
            _load = load;
        }

        public InMemoryTableSource(TableData data)
            : this(_ => data.ToStream())
        {
        }

        public TableStream Load(TableSourceContext context) => _load(context);
    }
}
