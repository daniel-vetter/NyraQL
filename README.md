# MyKusto

Eine KQL-ähnliche Abfragesprache für .NET-Anwendungen. Nutzer schreiben Skripte mit Pipes, die Engine
übersetzt so viel wie möglich nach SQL und führt den Rest im Speicher aus, mit identischer Bedeutung.

```
transactions
| where bookedAt >= ago(30d) and purpose !contains "miete"
| summarize total = sum(value: amount) by month = startofmonth(bookedAt)
| sort by month
```

## Funktionen

- **Sprache nach dem Vorbild von KQL**: `where`, `project`, `extend`, `summarize`, `join`, `union`,
  `let`, Teilabfragen mit `in`, nullsichere Vergleiche und mehr.
- **SQL wo möglich, Speicher wo nötig**: Ein Splitter entscheidet pro Abfrage, welcher Teil in der
  Datenbank läuft. Postgres und SQLite werden unterstützt.
- **Mandantenfähig**: Tabellen sind SQL-Abfragen mit Kontextwerten wie `{tenant}`, die erst beim
  Ausführen gebunden werden.
- **Eigene Funktionen**: mit C#-Implementierung, optionaler SQL-Übersetzung, Tabellen und eigenen
  Ergebnistypen als Argumenten. Damit lassen sich etwa Dashboards aus Bausteinen wie `kpi(...)` bauen.
- **Editor-Unterstützung**: Fehlermarkierung, Vervollständigung, Hover, Signaturhilfe, Hervorhebung und
  Formatierung, unabhängig von der Datenbank.
- **Keine Abhängigkeiten**: Die Bibliothek arbeitet gegen `DbConnection`. Den Treiber bringt die
  Anwendung mit.

## Beispiel

```csharp
var engine = QueryEngine.Create(SqlDialect.Detect(connection))
    .AddTable("transactions", t => t
        .Sql("SELECT * FROM buchungen WHERE mandant = {tenant}")
        .Column("amount", DataType.Decimal, sqlName: "betrag")
        .Column("purpose", DataType.String, sqlName: "zweck")
        .Column("bookedAt", DataType.DateTime, sqlName: "gebucht_am"))
    .AddFunction("net", f => f
        .Description("Betrag ohne 19 % Umsatzsteuer.")
        .Parameter("value", DataType.Decimal)
        .Returns(DataType.Decimal)
        .Implementation(i => i.Get<decimal?>("value") / 1.19m)
        .Sql("({value} / 1.19)"))
    .Build();

var result = await engine.RunAsync(code, connection, context: new() { ["tenant"] = tenantId });
if (result.IsSuccess)
    Render(result.Value);
else
    ShowErrors(result.Diagnostics, result.Error);
```

Die Engine ist nach `Build()` unveränderlich und kann als Singleton geteilt werden. Ein vollständiges,
lauffähiges Beispiel liegt in [MyKusto.Sample](MyKusto.Sample/Program.cs).

## Dokumentation

- [Sprachbeschreibung](docs/Sprache.md): Syntax, Operatoren, Funktionen und Unterschiede zu KQL
- [Einbindung](docs/Einbindung.md): Engine, Tabellen, Funktionen und Ausführen aus C#

## Projekte

| Projekt | Inhalt |
|---|---|
| `MyKusto` | die Bibliothek |
| `MyKusto.Tests` | Tests, darunter Vergleiche von SQL und Speicher gegen Postgres und SQLite |
| `MyKusto.Playground` | Blazor-App mit Monaco-Editor, zeigt Plan, SQL und Ergebnis |
| `MyKusto.Sample` | kleine Konsolen-App |

## Tests

```
dotnet test MyKusto.Tests
```

Die Vergleiche gegen Postgres laufen, wenn `MYKUSTO_POSTGRES` einen Connection-String enthält:

```
docker run -d --rm -p 55432:5432 -e POSTGRES_PASSWORD=mykusto -e POSTGRES_USER=mykusto -e POSTGRES_DB=mykusto postgres:18
MYKUSTO_POSTGRES="Host=127.0.0.1;Port=55432;Username=mykusto;Password=mykusto;Database=mykusto" dotnet test MyKusto.Tests
```

## Status

Vorabversion. Die API kann sich bis zur Version 1.0 noch ändern.
