namespace MyKusto
{
    /// <summary>Beschreibt eine eigene oder ersetzte Funktion. Entsteht in <see cref="QueryEngineBuilder.AddFunction(string, Action{FunctionBuilder})"/> und <see cref="QueryEngineBuilder.ReplaceFunction(string, Action{FunctionBuilder})"/>.</summary>
    public sealed class FunctionBuilder
    {
        private FunctionDefinition _function;
        private bool _inheritedSql;

        internal FunctionBuilder(FunctionDefinition function, bool inheritedSql = false)
        {
            _function = function;
            _inheritedSql = inheritedSql;
        }

        /// <summary>Setzt den Text für Hover und Vervollständigung.</summary>
        public FunctionBuilder Description(string description) =>
            Change(_function with { Description = description });

        /// <summary>Fügt einen Parameter hinzu. Argumente werden in der Sprache über diesen Namen übergeben.</summary>
        /// <param name="name">Der Name des Parameters.</param>
        /// <param name="type">Der Typ; neben skalaren Typen auch <see cref="DataType.AnyTable"/>, eine Tabelle mit festen Spalten oder ein <see cref="OpaqueType"/>.</param>
        /// <param name="isRequired">Ob das Argument angegeben werden muss.</param>
        /// <param name="description">Text für die Signaturhilfe.</param>
        /// <exception cref="ArgumentException">Ein Parameter mit diesem Namen ist bereits definiert.</exception>
        public FunctionBuilder Parameter(string name, DataType type, bool isRequired = true, string? description = null)
        {
            if (_function.Parameters.Any(p => p.Name == name))
                throw new ArgumentException($"Parameter '{name}' of '{_function.Name}' is already defined", nameof(name));
            return Change(_function with { Parameters = [.. _function.Parameters, new ParameterDefinition(name, type, isRequired, description)] });
        }

        /// <summary>Setzt einen festen Rückgabetyp.</summary>
        public FunctionBuilder Returns(DataType type) =>
            Change(_function with { ReturnType = type, ReturnTypeOf = null });

        /// <summary>Setzt einen Rückgabetyp, der vom Aufruf abhängt, etwa <c>c =&gt; c.InputType</c>. <c>null</c> bedeutet, dass der Aufruf ungültig ist.</summary>
        public FunctionBuilder Returns(Func<ReturnTypeContext, DataType?> type) =>
            Change(_function with { ReturnType = null, ReturnTypeOf = type });

        /// <summary>Kennzeichnet eine Funktion, die hinter <c>|</c> steht und die Tabelle davor als <see cref="FunctionInvocation.Table"/> bekommt.</summary>
        public FunctionBuilder TableInput() =>
            Change(_function with { HasTableInput = true });

        /// <summary>Setzt eine synchrone C#-Implementierung. Bei einer ersetzten Funktion entfällt damit die geerbte SQL-Übersetzung.</summary>
        public FunctionBuilder Implementation(Func<FunctionInvocation, object?> implementation) =>
            Implementation(FunctionImplementation.Sync(implementation));

        /// <summary>Setzt eine asynchrone C#-Implementierung. Bei einer ersetzten Funktion entfällt damit die geerbte SQL-Übersetzung.</summary>
        public FunctionBuilder Implementation(Func<FunctionInvocation, ValueTask<object?>> implementation)
        {
            if (_inheritedSql)
            {
                _inheritedSql = false;
                _function = _function with { Sql = null };
            }
            return Change(_function with { Implementation = implementation });
        }

        /// <summary>Setzt eine eigene Prüfung beim Schreiben. Sie liefert eine Fehlermeldung oder <c>null</c>, wenn der Aufruf gültig ist.</summary>
        public FunctionBuilder Validate(Func<ReturnTypeContext, string?> validate) =>
            Change(_function with { Validate = validate });

        /// <summary>Setzt die Übersetzung nach SQL als Vorlage, in der <c>{name}</c> für das übersetzte Argument steht.</summary>
        /// <param name="template">Die Vorlage; optionale und unbekannte Parameter sind beim Bauen ein Fehler.</param>
        public FunctionBuilder Sql(string template)
        {
            _inheritedSql = false;
            return Change(_function with { Sql = SqlTranslation.Template(template) });
        }

        /// <summary>Entfernt die SQL-Übersetzung, sodass die Funktion im Speicher läuft.</summary>
        public FunctionBuilder WithoutSql()
        {
            _inheritedSql = false;
            return Change(_function with { Sql = null });
        }

        /// <summary>Setzt die Übersetzung nach SQL als Code, etwa für optionale Argumente oder typabhängiges SQL.</summary>
        public FunctionBuilder Sql(Func<SqlCall, string> code)
        {
            _inheritedSql = false;
            return Change(_function with { Sql = SqlTranslation.Code(code) });
        }

        internal FunctionDefinition Build()
        {
            if (_function.ReturnType == null && _function.ReturnTypeOf == null)
                throw new ArgumentException($"Function '{_function.Name}' needs Returns(...)");
            if (_function.Implementation == null && !_function.IsAggregate)
                throw new ArgumentException($"Function '{_function.Name}' needs Implementation(...)");
            return _function;
        }

        private FunctionBuilder Change(FunctionDefinition function)
        {
            _function = function;
            return this;
        }
    }
}
