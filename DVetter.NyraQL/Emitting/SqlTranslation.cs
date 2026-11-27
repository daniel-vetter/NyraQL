namespace DVetter.NyraQL
{
    /// <summary>The translation of a function to SQL, as a template or as code.</summary>
    public sealed class SqlTranslation
    {
        private readonly string? _template;
        private readonly Func<SqlCall, string>? _code;

        private SqlTranslation(string? template, Func<SqlCall, string>? code)
        {
            _template = template;
            _code = code;
        }

        /// <summary>A template in which <c>{name}</c> stands for the translated argument.</summary>
        public static SqlTranslation Template(string template) => new(template, null);

        /// <summary>A translation as code, for example for optional arguments or type-dependent SQL.</summary>
        public static SqlTranslation Code(Func<SqlCall, string> code) => new(null, code);

        /// <summary>Turns a string into a template; see <see cref="Template"/>.</summary>
        public static implicit operator SqlTranslation(string template) => Template(template);

        /// <summary>Checks the translation against the function and returns it in executable form.</summary>
        /// <exception cref="ArgumentException">The template uses an unknown or optional parameter.</exception>
        public Func<SqlCall, string> Compile(FunctionDefinition function)
        {
            if (_code != null)
                return _code;
            SqlTemplate.ValidateTranslation(_template!, function);
            return SqlTemplate.Translation(_template!);
        }
    }
}
