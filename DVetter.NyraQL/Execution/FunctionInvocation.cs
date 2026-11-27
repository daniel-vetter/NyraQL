namespace DVetter.NyraQL
{
    /// <summary>A function call as the C# implementation receives it.</summary>
    /// <param name="Input">The table before <c>|</c> for functions with <see cref="FunctionBuilder.TableInput"/>; otherwise <c>null</c>.</param>
    /// <param name="Arguments">The arguments by parameter name; optional arguments that were not given are absent.</param>
    /// <param name="CancellationToken">Cancels the execution.</param>
    public sealed record FunctionInvocation(TableStream? Input, IReadOnlyDictionary<string, object?> Arguments, CancellationToken CancellationToken)
    {
        /// <summary>The table before <c>|</c>.</summary>
        /// <exception cref="InvalidOperationException">The function has no table input.</exception>
        public TableStream Table => Input ?? throw new InvalidOperationException("The function has no table input");
        /// <summary>Returns the argument as <typeparamref name="T"/>, or <c>default</c> if it is missing, <c>null</c> or of a different type.</summary>
        public T? Get<T>(string name) => Arguments.TryGetValue(name, out var value) && value is T typed ? typed : default;
        /// <summary>Whether the argument is given and not <c>null</c>.</summary>
        public bool Has(string name) => Arguments.TryGetValue(name, out var value) && value != null;
    }

    /// <summary>Helpers for implementations of <see cref="FunctionDefinition.Implementation"/>.</summary>
    public static class FunctionImplementation
    {
        /// <summary>Turns a synchronous implementation into the asynchronous form.</summary>
        public static Func<FunctionInvocation, ValueTask<object?>> Sync(Func<FunctionInvocation, object?> implementation) =>
            invocation => ValueTask.FromResult(implementation(invocation));
    }
}
