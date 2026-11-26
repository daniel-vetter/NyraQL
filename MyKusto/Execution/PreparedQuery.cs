namespace MyKusto
{
    /// <summary>Eine mit <see cref="QueryEngine.Prepare"/> geprüfte und geplante Abfrage.</summary>
    public sealed record PreparedQuery
    {
        internal PreparedQuery(AnalysisContext context, IReadOnlyList<Diagnostic> diagnostics, SplitPlan? plan, SqlQuery? sql, string? error)
        {
            Context = context;
            Diagnostics = diagnostics;
            Plan = plan;
            Sql = sql;
            Error = error;
        }

        /// <summary>Der Syntaxbaum und das Sprachmodell des Skripts.</summary>
        public AnalysisContext Context { get; internal init; }
        /// <summary>Die Fehler, die die Prüfung gefunden hat.</summary>
        public IReadOnlyList<Diagnostic> Diagnostics { get; internal init; }
        /// <summary>Der Plan mit SQL- und Speicher-Teil; <c>null</c>, wenn das Skript Fehler enthält oder nicht geplant werden konnte.</summary>
        public SplitPlan? Plan { get; internal init; }
        /// <summary>Die erzeugte SQL für den Datenbank-Teil; <c>null</c>, wenn alles im Speicher läuft.</summary>
        public SqlQuery? Sql { get; internal init; }
        /// <summary>Die Meldung, warum die Abfrage nicht ausführbar ist; sonst <c>null</c>.</summary>
        public string? Error { get; internal init; }
        /// <summary>Ob die Abfrage ausgeführt werden kann.</summary>
        public bool CanExecute => Plan != null && (Sql != null || Plan.SqlStageCount == 0);
    }
}
