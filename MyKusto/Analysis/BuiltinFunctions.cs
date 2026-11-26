using System.Text;

namespace MyKusto
{
    public static class BuiltinFunctions
    {
        public static readonly FunctionDefinition Strlen = new("strlen",
        [
            new ParameterDefinition("text", ScalarType.String, Description: "Der Text, dessen Länge bestimmt wird."),
        ], DataType.Long, Description: "Liefert die Anzahl der Zeichen eines Texts.", Implementation: FunctionImplementation.Sync(StrlenImplementation));
        public static readonly FunctionDefinition Substring = new("substring",
        [
            new ParameterDefinition("text", ScalarType.String, Description: "Der Text, aus dem ausgeschnitten wird."),
            new ParameterDefinition("start", ScalarType.Long, Description: "Position des ersten Zeichens, beginnend bei 0."),
            new ParameterDefinition("length", ScalarType.Long, IsRequired: false, Description: "Anzahl der Zeichen. Ohne Angabe bis zum Ende des Texts."),
        ], DataType.String, Description: "Schneidet einen Teil aus einem Text aus.", Implementation: FunctionImplementation.Sync(SubstringImplementation));
        public static readonly IReadOnlyList<FunctionDefinition> All = [Strlen, Substring];

        private static object? StrlenImplementation(FunctionInvocation invocation)
        {
            var text = invocation.Get<string>("text");
            return text == null ? null : (long)text.EnumerateRunes().Count();
        }

        private static object? SubstringImplementation(FunctionInvocation invocation)
        {
            var text = invocation.Get<string>("text");
            if (text == null || !invocation.Has("start") || (invocation.Arguments.ContainsKey("length") && !invocation.Has("length")))
                return null;

            var runes = text.EnumerateRunes().ToArray();
            var start = invocation.Get<long>("start");
            var end = (long)runes.Length;
            if (invocation.Has("length"))
            {
                var length = invocation.Get<long>("length");
                if (length < 0)
                    throw new InvalidOperationException("negative substring length not allowed");
                end = Math.Min(end, start + length);
            }

            var from = Math.Clamp(start, 0, runes.Length);
            var result = new StringBuilder();
            for (var i = from; i < end; i++)
                result.Append(runes[i].ToString());
            return result.ToString();
        }
    }
}
