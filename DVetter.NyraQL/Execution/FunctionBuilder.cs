namespace DVetter.NyraQL
{
    /// <summary>Describes a custom or replaced function. Created in <see cref="QueryEngineBuilder.AddFunction(string, Action{FunctionBuilder})"/> and <see cref="QueryEngineBuilder.ReplaceFunction(string, Action{FunctionBuilder})"/>.</summary>
    public sealed class FunctionBuilder
    {
        private FunctionDefinition _function;
        private bool _inheritedSql;

        internal FunctionBuilder(FunctionDefinition function, bool inheritedSql = false)
        {
            _function = function;
            _inheritedSql = inheritedSql;
        }

        /// <summary>Sets the text for hover and completion.</summary>
        public FunctionBuilder Description(string description) =>
            Change(_function with { Description = description });

        /// <summary>Adds a parameter. In the language, arguments are passed by this name.</summary>
        /// <param name="name">The name of the parameter.</param>
        /// <param name="type">The type; besides scalar types also <see cref="DataType.AnyTable"/>, a table with fixed columns or an <see cref="OpaqueType"/>.</param>
        /// <param name="isRequired">Whether the argument must be given.</param>
        /// <param name="description">Text for signature help.</param>
        /// <exception cref="ArgumentException">A parameter with this name is already defined.</exception>
        public FunctionBuilder Parameter(string name, DataType type, bool isRequired = true, string? description = null)
        {
            if (_function.Parameters.Any(p => p.Name == name))
                throw new ArgumentException($"Parameter '{name}' of '{_function.Name}' is already defined", nameof(name));
            return Change(_function with { Parameters = [.. _function.Parameters, new ParameterDefinition(name, type, isRequired, description)] });
        }

        /// <summary>Sets a fixed return type.</summary>
        public FunctionBuilder Returns(DataType type) =>
            Change(_function with { ReturnType = type, ReturnTypeOf = null });

        /// <summary>Sets a return type that depends on the call, such as <c>c =&gt; c.InputType</c>. <c>null</c> means the call is invalid.</summary>
        public FunctionBuilder Returns(Func<ReturnTypeContext, DataType?> type) =>
            Change(_function with { ReturnType = null, ReturnTypeOf = type });

        /// <summary>Marks a function that follows a <c>|</c> and receives the table before it as <see cref="FunctionInvocation.Table"/>.</summary>
        public FunctionBuilder TableInput() =>
            Change(_function with { HasTableInput = true });

        /// <summary>Sets a synchronous C# implementation. For a replaced function, this drops the inherited SQL translation.</summary>
        public FunctionBuilder Implementation(Func<FunctionInvocation, object?> implementation) =>
            Implementation(FunctionImplementation.Sync(implementation));

        /// <summary>Sets an asynchronous C# implementation. For a replaced function, this drops the inherited SQL translation.</summary>
        public FunctionBuilder Implementation(Func<FunctionInvocation, ValueTask<object?>> implementation)
        {
            if (_inheritedSql)
            {
                _inheritedSql = false;
                _function = _function with { Sql = null };
            }
            return Change(_function with { Implementation = implementation });
        }

        /// <summary>Sets a custom validation while typing. It returns an error message, or <c>null</c> if the call is valid.</summary>
        public FunctionBuilder Validate(Func<ReturnTypeContext, string?> validate) =>
            Change(_function with { Validate = validate });

        /// <summary>Sets the SQL translation as a template in which <c>{name}</c> stands for the translated argument.</summary>
        /// <param name="template">The template; optional and unknown parameters are an error when building.</param>
        public FunctionBuilder Sql(string template)
        {
            _inheritedSql = false;
            return Change(_function with { Sql = SqlTranslation.Template(template) });
        }

        /// <summary>Removes the SQL translation so that the function runs in memory.</summary>
        public FunctionBuilder WithoutSql()
        {
            _inheritedSql = false;
            return Change(_function with { Sql = null });
        }

        /// <summary>Sets the SQL translation as code, for example for optional arguments or type-dependent SQL.</summary>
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
