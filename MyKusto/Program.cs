namespace MyKusto
{
    internal class Program
    {
        static void Main(string[] args)
        {
            var reader = new Reader("1 + 2");
            var parser = new Parser(reader);

            if (!parser.TryParseExpression(out var expression))
                throw new Exception("Failed to parse expression");

            Console.WriteLine(expression);
        }
    }
}
