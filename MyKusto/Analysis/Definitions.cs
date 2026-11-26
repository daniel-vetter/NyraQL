namespace MyKusto
{
    public sealed record FunctionDefinition(string Name, IReadOnlyList<ParameterDefinition> Parameters);

    public sealed record ParameterDefinition(string Name, bool IsRequired = true);
}
