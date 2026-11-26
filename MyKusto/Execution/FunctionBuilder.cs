namespace MyKusto
{
    public sealed class FunctionBuilder
    {
        private FunctionDefinition _function;
        private bool _inheritedSql;

        internal FunctionBuilder(FunctionDefinition function, bool inheritedSql = false)
        {
            _function = function;
            _inheritedSql = inheritedSql;
        }

        public FunctionBuilder Description(string description) =>
            Change(_function with { Description = description });

        public FunctionBuilder Parameter(string name, DataType type, bool isRequired = true, string? description = null)
        {
            if (_function.Parameters.Any(p => p.Name == name))
                throw new ArgumentException($"Parameter '{name}' of '{_function.Name}' is already defined", nameof(name));
            return Change(_function with { Parameters = [.. _function.Parameters, new ParameterDefinition(name, type, isRequired, description)] });
        }

        public FunctionBuilder Returns(DataType type) =>
            Change(_function with { ReturnType = type, ReturnTypeOf = null });

        public FunctionBuilder Returns(Func<ReturnTypeContext, DataType?> type) =>
            Change(_function with { ReturnType = null, ReturnTypeOf = type });

        public FunctionBuilder TableInput() =>
            Change(_function with { HasTableInput = true });

        public FunctionBuilder Implementation(Func<FunctionInvocation, object?> implementation) =>
            Implementation(FunctionImplementation.Sync(implementation));

        public FunctionBuilder Implementation(Func<FunctionInvocation, ValueTask<object?>> implementation)
        {
            if (_inheritedSql)
            {
                _inheritedSql = false;
                _function = _function with { Sql = null };
            }
            return Change(_function with { Implementation = implementation });
        }

        public FunctionBuilder Validate(Func<ReturnTypeContext, string?> validate) =>
            Change(_function with { Validate = validate });

        public FunctionBuilder Sql(string template)
        {
            _inheritedSql = false;
            return Change(_function with { Sql = SqlTranslation.Template(template) });
        }

        public FunctionBuilder WithoutSql()
        {
            _inheritedSql = false;
            return Change(_function with { Sql = null });
        }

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
