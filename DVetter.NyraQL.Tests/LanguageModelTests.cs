namespace DVetter.NyraQL.Tests
{
    public class LanguageModelTests
    {
        [Fact]
        public void TestBuiltinFunctionsAreAlwaysAvailable()
        {
            var model = new LanguageModel([], []);
            Assert.Same(BuiltinFunctions.Strlen, model.FindFunction("strlen"));
        }

        [Fact]
        public void TestFunctionMustNotRedefineBuiltin()
        {
            var function = new FunctionDefinition
            {
                Name = "strlen",
                ReturnType = DataType.Long,
            };
            Assert.Throws<ArgumentException>(() => new LanguageModel([], [function]));
        }

        [Fact]
        public void TestPostgresTranslatesAllBuiltins()
        {
            Assert.All(BuiltinFunctions.All, f => Assert.True(PostgresEmitter.CanTranslate(f), f.Name));
        }
    }
}
