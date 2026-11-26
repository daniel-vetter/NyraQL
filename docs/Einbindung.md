# MyKusto einbinden

Diese Seite beschreibt die C#-Seite: wie eine Anwendung eine Engine baut, Tabellen und Funktionen
bereitstellt und Skripte ausführt. Die Sprache selbst beschreibt [Sprache.md](Sprache.md).

## Engine bauen

Eine Engine wird einmal beim Start konfiguriert. `Build()` liefert ein unveränderliches Objekt, das
sich gefahrlos zwischen Threads und Requests teilen lässt, etwa als Singleton:

```csharp
services.AddSingleton(QueryEngine.Create(SqlDialect.Postgres)
    .AddTable("transactions", new SqlTableSource
    {
        Sql = "SELECT * FROM buchungen WHERE mandant = {tenant}",
        Columns =
        [
            new SqlColumn { Name = "amount", Type = DataType.Decimal, SqlName = "betrag" },
            new SqlColumn { Name = "purpose", Type = DataType.String, SqlName = "zweck" },
            new SqlColumn { Name = "bookedAt", Type = DataType.DateTime, SqlName = "gebucht_am" },
        ],
    })
    .AddTable("users", new SqlTableSource { Table = "benutzer", Columns = [new SqlColumn { Name = "name", Type = DataType.String }], IsGlobal = true })
    .AddFunction(renderBarChart)
    .AddParameter("since", DataType.DateTime, "Beginn des Zeitraums")
    .WithLimits(new ExecutionLimits(MaxResultRows: 10_000, Timeout: TimeSpan.FromSeconds(30)))
    .RequireContext()
    .Build());
```

`SqlDialect.Detect(connection)` erkennt den Dialekt an einer Verbindung von Npgsql oder SQLite.

Der Builder selbst ist nicht threadsicher. Er wird auf einem Thread befüllt, danach nur noch die Engine
benutzt. Spätere Änderungen am Builder ändern eine bereits gebaute Engine nicht.

## Tabellen

`AddTable` bekommt einen Namen und eine Quelle. Die Quelle bringt ihre Spalten mit:

| Quelle | Bedeutung |
|---|---|
| `new SqlTableSource { Table = "tbl", Columns = [...] }` | eine Tabelle der Datenbank |
| `new SqlTableSource { Sql = "SELECT … {tenant}", Columns = [...] }` | eine SQL-Abfrage, `{name}` wird beim Ausführen aus dem Kontext gebunden |
| `new InMemoryTableSource { Columns = [...], Load = ctx => … }` | Daten aus dem Speicher, `ctx.Values` enthält den Kontext |
| `InMemoryTableSource.From(tableData)` | feste Daten aus dem Speicher |

- Eine `SqlColumn` braucht `Name` und `Type`. Ohne `SqlName` heißt sie in SQL so wie in der Sprache. `Storage` und
  `TimeZone` legen fest, wie Zeitpunkte gespeichert sind (UTC, mit Zeitzone oder lokale Zeit).
- Eine `SqlTableSource` braucht genau eins von `Table` und `Sql`.
- `RequireContext()` prüft beim Bauen, dass jede SQL-Tabelle einen Kontextwert wie `{tenant}` nutzt oder
  mit `IsGlobal = true` ausdrücklich für alle freigegeben ist.
- SQL- und Speicher-Tabellen lassen sich in einer Abfrage mischen. Was nur SQL-Tabellen betrifft, läuft in
  der Datenbank, der Rest im Speicher.

## Ausführen

```csharp
var result = await engine.RunAsync(code, connection,
    parameters: new() { ["since"] = DateTime.UtcNow.AddDays(-30) },
    context: new() { ["tenant"] = tenantId },
    transaction: currentTransaction);

if (!result.IsSuccess)
    ShowErrors(result.Diagnostics, result.Error);   // Diagnostics: Start, Length, Message
else
    Render(result.Value);                           // TableData, eigenes DTO oder einfacher Wert
```

- `result.Value` ist der Wert des letzten Ausdrucks im Skript, bei Tabellen bereits vollständig geladen.
- Fehler im Skript, Laufzeitfehler wie Division durch 0 und überschrittene Grenzen kommen als Ergebnis
  zurück. Programmfehler bleiben Ausnahmen, etwa eine fehlende Verbindung, obwohl die Abfrage die
  Datenbank braucht. Fehler der Datenbank selbst kommen ebenfalls als Ausnahme.
- Eine geschlossene Verbindung öffnet die Engine selbst und schließt sie danach wieder. Eine laufende
  Transaktion wird an jeden Befehl weitergegeben.
- Eine `DbConnection` ist nicht threadsicher. Gleichzeitige Ausführungen brauchen eigene Verbindungen.

Für den Editor liefert `engine.LanguageService` Fehlermarkierungen, Vervollständigung, Hover,
Signaturhilfe und Hervorhebung. Eine Datenbank braucht er dafür nicht.

## Funktionen

Jede Funktion hat eine C#-Implementierung. Optional kommt mit `Sql` eine Übersetzung nach SQL dazu.
Dann kann der Teil der Abfrage, in dem sie vorkommt, in der Datenbank laufen. Ohne Übersetzung läuft er im
Speicher.

```csharp
var isSuspicious = new FunctionDefinition
{
    Name = "isSuspicious",
    Parameters = [new ParameterDefinition("text", DataType.String)],
    ReturnType = DataType.Bool,
    Description = "Prüft, ob ein Verwendungszweck verdächtig aussieht.",
    Implementation = FunctionImplementation.Sync(i => Suspicious.IsMatch(i.Get<string>("text") ?? "")),
    Sql = "({text} ~* 'casino|lotto|wette')",
};

var shout = new FunctionDefinition
{
    Name = "shout",
    Parameters = [new ParameterDefinition("text", DataType.String), new ParameterDefinition("suffix", DataType.String, IsRequired: false)],
    ReturnType = DataType.String,
    Implementation = FunctionImplementation.Sync(i => i.Get<string>("text") + (i.Get<string>("suffix") ?? "!")),
    Sql = SqlTranslation.Code(c => $"({c["text"]} || {c.Or("suffix", "'!'")})"),
};

builder.AddFunction(isSuspicious).AddFunction(shout).AddFunction(renderBarChart);
```

- Pflicht ist nur `Name`. Dazu kommt entweder ein fester `ReturnType` oder `ReturnTypeOf`, das den Typ aus
  den Argumenten bestimmt, etwa `c => c.InputType` für Funktionen, die ihre Eingabetabelle durchreichen.
- `Sql` gilt für die Datenbank, mit der die Engine arbeitet. Wer mehrere Dialekte bedient, setzt es pro
  Engine mit `with { Sql = … }`.
- In einer Vorlage stehen `{name}` für die bereits übersetzten Argumente. Unbekannte Namen und optionale
  Parameter sind beim Bauen ein Fehler. Für optionale Argumente oder typabhängiges SQL nimmt man die
  Code-Form mit `SqlCall`.
- SQL und C# müssen dasselbe Ergebnis liefern. Sonst hängt das Ergebnis davon ab, wo der Teil der
  Abfrage ausgeführt wird.

### Eingebaute Funktionen ersetzen

`ReplaceFunction` ersetzt eine eingebaute Funktion samt Implementierung und SQL:

```csharp
.ReplaceFunction(BuiltinFunctions.ToLower with { Sql = "lower({text})" })
.ReplaceFunction(BuiltinFunctions.Trim)
.ReplaceFunction(BuiltinFunctions.Trim with
{
    Implementation = FunctionImplementation.Sync(i => i.Get<string>("text")?.Trim()),
    Sql = "btrim({text}, E' \\t\\n')",
})
```

- Wer eine eingebaute Definition übergibt, behält deren C#-Implementierung und ändert nur das SQL. Das
  passt, wenn sich die Bedeutung nicht ändert, etwa für einen Index oder eine Datenbank, der eine
  Funktion fehlt.
- Wer die Bedeutung ändert, muss C# und SQL gemeinsam ändern.
- Ohne `Sql` läuft die ersetzte Funktion im Speicher. Die alte Übersetzung wird nie übernommen.
- Aggregationen (`count`, `sum`, `avg`, `min`, `max`, `dcount`) lassen sich nicht ersetzen.

Die eingebauten Übersetzungen der Dialekte nutzen dieselben Vorlagen und dieselbe Code-Form.
