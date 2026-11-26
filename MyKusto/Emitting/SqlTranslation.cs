namespace MyKusto
{
    /// <summary>Die Übersetzung einer Funktion nach SQL, als Vorlage oder als Code.</summary>
    public sealed class SqlTranslation
    {
        private readonly string? _template;
        private readonly Func<SqlCall, string>? _code;

        private SqlTranslation(string? template, Func<SqlCall, string>? code)
        {
            _template = template;
            _code = code;
        }

        /// <summary>Eine Vorlage, in der <c>{name}</c> für das übersetzte Argument steht.</summary>
        public static SqlTranslation Template(string template) => new(template, null);

        /// <summary>Eine Übersetzung als Code, etwa für optionale Argumente oder typabhängiges SQL.</summary>
        public static SqlTranslation Code(Func<SqlCall, string> code) => new(null, code);

        /// <summary>Macht aus einem Text eine Vorlage, siehe <see cref="Template"/>.</summary>
        public static implicit operator SqlTranslation(string template) => Template(template);

        /// <summary>Prüft die Übersetzung gegen die Funktion und liefert sie als ausführbare Form.</summary>
        /// <exception cref="ArgumentException">Die Vorlage verwendet einen unbekannten oder optionalen Parameter.</exception>
        public Func<SqlCall, string> Compile(FunctionDefinition function)
        {
            if (_code != null)
                return _code;
            SqlTemplate.ValidateTranslation(_template!, function);
            return SqlTemplate.Translation(_template!);
        }
    }
}
