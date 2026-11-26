# MyKusto einbinden

Diese Seite beschreibt die C#-Seite: wie eine Anwendung eine Engine baut, Tabellen und Funktionen
bereitstellt und Skripte ausführt. Die Sprache selbst beschreibt [Sprache.md](Sprache.md).

## Engine bauen

Eine Engine wird einmal beim Start konfiguriert. `Build()` liefert ein unveränderliches Objekt, das
sich gefahrlos zwischen Threads und Requests teilen lässt, etwa als Singleton:

```csharp
services.AddSingleton(QueryEngine.Create(SqlDialect.Postgres)
    .AddTable("transactions", t => t
        .Sql("SELECT * FROM buchungen WHERE mandant = {tenant}")
        .Column("amount", DataType.Decimal, sqlName: "betrag")
        .Column("purpose", DataType.String, sqlName: "zweck")
        .Column("bookedAt", DataType.DateTime, sqlName: "gebucht_am"))
    .AddTable("users", t => t
        .Sql("SELECT * FROM benutzer")
        .Column("name", DataType.String))
    .AddFunction("net", f => f
        .Description("Betrag ohne 19 % Umsatzsteuer.")
        .Parameter("value", DataType.Decimal)
        .Returns(DataType.Decimal)
        .Implementation(i => i.Get<decimal?>("value") / 1.19m)
        .Sql("({value} / 1.19)"))
    .AddParameter("since", DataType.DateTime, "Beginn des Zeitraums")
    .WithLimits(new ExecutionLimits(MaxResultRows: 10_000, Timeout: TimeSpan.FromSeconds(30)))
    .Build());
```

`SqlDialect.Detect(connection)` erkennt den Dialekt an einer Verbindung von Npgsql oder SQLite.

Der Builder selbst ist nicht threadsicher. Er wird auf einem Thread befüllt, danach nur noch die Engine
benutzt. Spätere Änderungen am Builder ändern eine bereits gebaute Engine nicht.

## Tabellen

`AddTable(name, t => …)` legt eine Tabelle an. Die erste Methode wählt die Art der Quelle, danach kommen
die Spalten. Ohne Quelle kommt man gar nicht an `Column`, und nach `Sql` bietet der Builder nur noch an,
was zu SQL-Tabellen passt:

```csharp
.AddTable("transactions", t => t
    .Sql("SELECT * FROM buchungen WHERE mandant = {tenant}")
    .Column("amount", DataType.Decimal, sqlName: "betrag"))
.AddTable("users", t => t
    .Sql("SELECT * FROM benutzer")
    .Column("name", DataType.String))
.AddTable("labels", t => t
    .Load(ctx => LoadLabels(ctx.Values["tenant"]))
    .Column("label", DataType.String))
.AddTable("fixed", t => t.Data(tableData))
```

| Quelle | Bedeutung |
|---|---|
| `.Sql("SELECT … {tenant}")` | eine SQL-Abfrage, `{name}` wird beim Ausführen aus dem Kontext gebunden |
| `.Load(ctx => …)` | lädt die Daten bei jeder Ausführung, `ctx.Values` enthält den Kontext |
| `.Data(tableData)` | feste Daten, die Spalten kommen aus den Daten |

- Eine SQL-Tabelle ist immer eine Abfrage, nie direkt eine Tabelle der Datenbank. So legt die Anwendung
  bewusst fest, was Nutzer sehen: welche Zeilen (etwa nur der eigene Mandant) und welche Spalten. Das
  Speichermodell der Datenbank bleibt vom Modell getrennt, mit dem Nutzer arbeiten. Für die Datenbank
  kostet die Abfrage nichts, sie wird beim Planen aufgelöst.
- `.Column(name, type, sqlName:, storage:, timeZone:)` legt eine SQL-Spalte an. Ohne `sqlName` heißt
  sie in SQL so wie in der Sprache. `storage` und `timeZone` legen fest, wie Zeitpunkte gespeichert sind
  (UTC, mit Zeitzone oder lokale Zeit). Speicher-Tabellen kennen nur Name und Typ.
- Jede Tabelle braucht mindestens eine Spalte.
- Ein Kontextwert wie `{tenant}` muss beim Ausführen mitkommen. Fehlt er, bricht die Ausführung ab, statt
  ohne Filter zu laufen. Ob jede Tabelle überhaupt nach Mandant filtert, liegt bei der Anwendung.
- SQL- und Speicher-Tabellen lassen sich in einer Abfrage mischen. Was nur SQL-Tabellen betrifft, läuft in
  der Datenbank, der Rest im Speicher.

Die Builder sind eine Bequemlichkeit. Eine fertige Quelle geht genauso, etwa wenn mehrere Engines
dieselbe Tabelle nutzen:

```csharp
.AddTable(new SqlTableSource
{
    Name = "users",
    Sql = "SELECT * FROM benutzer",
    Columns = [new SqlColumn { Name = "name", Type = DataType.String }],
})
.AddTable(new InMemoryTableSource { Name = "labels", Columns = [...], Load = ctx => … })
.AddTable(InMemoryTableSource.From("fixed", tableData))
```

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

`AddFunction(name, f => …)` beschreibt eine Funktion:

| Methode | Bedeutung |
|---|---|
| `.Description(text)` | Text für Hover und Vervollständigung |
| `.Parameter(name, type, isRequired:, description:)` | ein Parameter, `type` kann auch `DataType.AnyTable` oder ein Ergebnistyp sein |
| `.Returns(type)` / `.Returns(c => …)` | fester Rückgabetyp oder einer, der vom Aufruf abhängt, etwa `c => c.InputType` |
| `.TableInput()` | die Funktion steht hinter `\|` und bekommt die Tabelle davor |
| `.Implementation(i => …)` | die C#-Implementierung, synchron oder mit `async` |
| `.Validate(c => …)` | eigene Prüfung beim Schreiben, liefert eine Fehlermeldung oder `null` |
| `.Sql("…")` / `.Sql(c => …)` | optionale Übersetzung nach SQL als Vorlage oder Code |

Pflicht sind `Returns` und `Implementation`.

```csharp
.AddFunction("isSuspicious", f => f
    .Parameter("text", DataType.String)
    .Returns(DataType.Bool)
    .Implementation(i => Suspicious.IsMatch(i.Get<string>("text") ?? ""))
    .Sql("({text} ~* 'casino|lotto|wette')"))
.AddFunction("shout", f => f
    .Parameter("text", DataType.String)
    .Parameter("suffix", DataType.String, isRequired: false)
    .Returns(DataType.String)
    .Implementation(i => i.Get<string>("text") + (i.Get<string>("suffix") ?? "!"))
    .Sql(c => $"({c["text"]} || {c.Or("suffix", "'!'")})"))
```

- Mit `.Sql` kann der Teil der Abfrage, in dem die Funktion vorkommt, in der Datenbank laufen. Ohne
  Übersetzung läuft er im Speicher.
- In einer Vorlage stehen `{name}` für die bereits übersetzten Argumente. Unbekannte Namen und optionale
  Parameter sind beim Bauen ein Fehler. Für optionale Argumente oder typabhängiges SQL nimmt man die
  Code-Form mit `SqlCall`.
- SQL und C# müssen dasselbe Ergebnis liefern. Sonst hängt das Ergebnis davon ab, wo der Teil der
  Abfrage ausgeführt wird.
- Eine fertige `FunctionDefinition` lässt sich auch direkt übergeben: `AddFunction(definition)`. Das passt
  für Definitionen, die mehrere Engines teilen.

### Eingebaute Funktionen ersetzen

`ReplaceFunction(name, f => …)` startet mit der eingebauten Funktion, ihrer Implementierung und ihrer
SQL-Übersetzung. Man ändert nur, was man ändern will:

```csharp
.ReplaceFunction("tolower", f => f.Sql("lower({text})"))
.ReplaceFunction("trim", f => f.WithoutSql())
.ReplaceFunction("trim", f => f
    .Implementation(i => i.Get<string>("text")?.Trim())
    .Sql("btrim({text}, E' \\t\\n')"))
```

- Eine neue `Implementation` verwirft die geerbte SQL-Übersetzung, weil sich damit die Bedeutung ändern
  kann. Wer beides will, gibt danach `.Sql(…)` an.
- `.WithoutSql()` lässt die Funktion im Speicher laufen.
- Aggregationen (`count`, `sum`, `avg`, `min`, `max`, `dcount`) lassen sich nicht ersetzen.

Die eingebauten Übersetzungen der Dialekte nutzen dieselben Vorlagen und dieselbe Code-Form.
