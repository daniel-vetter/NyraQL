namespace MyKusto
{
    /// <summary>Ein Aufruf einer Funktion, wie ihn die C#-Implementierung bekommt.</summary>
    /// <param name="Input">Die Tabelle vor <c>|</c> bei Funktionen mit <see cref="FunctionBuilder.TableInput"/>, sonst <c>null</c>.</param>
    /// <param name="Arguments">Die Argumente nach Parametername; nicht angegebene optionale Argumente fehlen.</param>
    /// <param name="CancellationToken">Bricht die Ausführung ab.</param>
    public sealed record FunctionInvocation(TableStream? Input, IReadOnlyDictionary<string, object?> Arguments, CancellationToken CancellationToken)
    {
        /// <summary>Die Tabelle vor <c>|</c>.</summary>
        /// <exception cref="InvalidOperationException">Die Funktion hat keine Tabelle als Eingabe.</exception>
        public TableStream Table => Input ?? throw new InvalidOperationException("The function has no table input");
        /// <summary>Liefert das Argument als <typeparamref name="T"/> oder <c>default</c>, wenn es fehlt, <c>null</c> ist oder einen anderen Typ hat.</summary>
        public T? Get<T>(string name) => Arguments.TryGetValue(name, out var value) && value is T typed ? typed : default;
        /// <summary>Ob das Argument angegeben und nicht <c>null</c> ist.</summary>
        public bool Has(string name) => Arguments.TryGetValue(name, out var value) && value != null;
    }

    /// <summary>Hilfen für Implementierungen von <see cref="FunctionDefinition.Implementation"/>.</summary>
    public static class FunctionImplementation
    {
        /// <summary>Macht aus einer synchronen Implementierung die asynchrone Form.</summary>
        public static Func<FunctionInvocation, ValueTask<object?>> Sync(Func<FunctionInvocation, object?> implementation) =>
            invocation => ValueTask.FromResult(implementation(invocation));
    }
}
