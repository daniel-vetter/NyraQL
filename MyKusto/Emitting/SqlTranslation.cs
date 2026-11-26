namespace MyKusto
{
    public sealed class SqlTranslation
    {
        private readonly string? _template;
        private readonly Func<SqlCall, string>? _code;

        private SqlTranslation(string? template, Func<SqlCall, string>? code)
        {
            _template = template;
            _code = code;
        }

        public static SqlTranslation Template(string template) => new(template, null);

        public static SqlTranslation Code(Func<SqlCall, string> code) => new(null, code);

        public static implicit operator SqlTranslation(string template) => Template(template);

        public Func<SqlCall, string> Compile(FunctionDefinition function)
        {
            if (_code != null)
                return _code;
            SqlTemplate.ValidateTranslation(_template!, function);
            return SqlTemplate.Translation(_template!);
        }
    }
}
