namespace DVetter.NyraQL.Tests
{
    internal static class TestHelper
    {
        public static bool HasErrors(SyntaxNode node) =>
            node.Error != null || node.GetChildren().Any(HasErrors);
    }
}
