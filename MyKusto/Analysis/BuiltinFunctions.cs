namespace MyKusto
{
    public static class BuiltinFunctions
    {
        public static readonly FunctionDefinition Strlen = new("strlen",
        [
            new ParameterDefinition("text", ScalarType.String, Description: "Der Text, dessen Länge bestimmt wird."),
        ], DataType.Long, Description: "Liefert die Anzahl der Zeichen eines Texts.");
        public static readonly FunctionDefinition Substring = new("substring",
        [
            new ParameterDefinition("text", ScalarType.String, Description: "Der Text, aus dem ausgeschnitten wird."),
            new ParameterDefinition("start", ScalarType.Long, Description: "Position des ersten Zeichens, beginnend bei 0."),
            new ParameterDefinition("length", ScalarType.Long, IsRequired: false, Description: "Anzahl der Zeichen. Ohne Angabe bis zum Ende des Texts."),
        ], DataType.String, Description: "Schneidet einen Teil aus einem Text aus.");
        public static readonly IReadOnlyList<FunctionDefinition> All = [Strlen, Substring];
    }
}
