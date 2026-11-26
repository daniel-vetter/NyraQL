# MyKusto – Sprachbeschreibung

MyKusto ist eine Abfragesprache nach dem Vorbild von KQL (Kusto Query Language). Ein Skript besteht aus
beliebig vielen [`let`](#let)-Zeilen und einem letzten Ausdruck. Der Wert dieses Ausdrucks ist das
Ergebnis: meist eine Tabelle, aber auch ein einzelner Wert oder das Ergebnis einer
[Funktion der Anwendung](#funktionen-der-anwendung), etwa ein Diagramm. Typisch ist eine Abfrage, die
mit einer Tabelle beginnt. Deren Zeilen fließen dann durch eine Kette von Operatoren, getrennt durch `|`:

```mykusto
transactions
| where amount > 100 and bookedAt > ago(90d)
| summarize total = sum(value: amount) by purpose
| sort by total desc
| take 10
```

Jeder Schritt bekommt eine Tabelle und gibt eine Tabelle weiter. Welche Tabellen und Spalten es gibt, legt
die Anwendung fest. Die Beispiele hier verwenden diese Tabellen:

| Tabelle        | Spalten                                                     |
|----------------|-------------------------------------------------------------|
| `transactions` | `amount: decimal`, `purpose: string`, `bookedAt: datetime`  |
| `categories`   | `purpose: string`, `category: string`, `budget: long`       |
| `users`        | `name: string`                                              |

## Inhalt

1. [Grundlagen](#grundlagen)
2. [Datentypen und Literale](#datentypen-und-literale)
3. [Ausdrücke und Operatoren](#ausdrücke-und-operatoren)
4. [Leere Werte (null)](#leere-werte-null)
5. [Abfrageoperatoren](#abfrageoperatoren)
6. [let](#let)
7. [Funktionen](#funktionen)
8. [Parameter](#parameter)
9. [Funktionen der Anwendung](#funktionen-der-anwendung)
10. [Ausführung](#ausführung)
11. [Unterschiede zu KQL](#unterschiede-zu-kql)

## Grundlagen

- **Groß-/Kleinschreibung** zählt bei Schlüsselwörtern, Tabellen, Spalten und Funktionen: `where`, nicht `Where`.
- **Namen** beginnen mit einem Buchstaben oder `_` und bestehen aus Buchstaben, Ziffern und `_`.
- **Kommentare** beginnen mit `//` und reichen bis zum Zeilenende.
- **Leerraum und Zeilenumbrüche** sind beliebig. Üblich ist jeder Operator in einer eigenen Zeile, beginnend mit `|`.
- **Klammern** fassen eine Abfrage zusammen, etwa als Quelle: `(transactions | where amount > 0) | take 5`.

```mykusto
// Die fünf größten Buchungen
transactions
| top 5 by amount
```

## Datentypen und Literale

| Typ        | Bedeutung                                   | Literale                                        |
|------------|---------------------------------------------|-------------------------------------------------|
| `long`     | Ganze Zahl, 64 Bit                          | `42`, `0`                                       |
| `decimal`  | Dezimalzahl, exakt                          | `9.99`, `0.5`                                   |
| `real`     | Gleitkommazahl                              | kein Literal, entsteht durch `toreal(...)`      |
| `string`   | Text                                        | `"Miete"`, `'abo'`                              |
| `bool`     | Wahrheitswert                               | `true`, `false`                                 |
| `datetime` | Zeitpunkt, immer UTC                        | `datetime(2026-01-31)`, `datetime(2026-01-31 12:30)` |
| `timespan` | Zeitspanne                                  | `90d`, `12h`, `30m`, `10s`, `250ms`, `1.5h`     |

Für jeden Typ gibt es den leeren Wert `null`.

**Zahlen.** Eine Zahl ohne Punkt ist `long`, eine mit Punkt `decimal`. Negative Zahlen schreibt man mit
vorangestelltem Minus: `-5`. Exponenten wie `1e3` gibt es nicht.

**Texte.** Texte stehen in doppelten oder einfachen Anführungszeichen. Der Backslash leitet ein
Escape ein: `\n` (Zeilenumbruch), `\t` (Tabulator), `\r`, `\"`, `\'` und `\\`.

**Zeitpunkte.** `datetime(...)` akzeptiert `JJJJ-MM-TT`, optional mit Uhrzeit `HH:mm`, `HH:mm:ss` oder
mit Sekundenbruchteilen. Zwischen Datum und Uhrzeit steht ein Leerzeichen oder `T`. Alle Zeitpunkte sind UTC.

**Zeitspannen.** Zeitspannen bestehen aus einer Zahl und einer Einheit: `d` (Tage), `h` (Stunden),
`m` (Minuten), `s` (Sekunden), `ms` (Millisekunden). Die Zahl darf Nachkommastellen haben: `1.5h`.

## Ausdrücke und Operatoren

### Rangfolge

Von schwach bindend nach stark bindend:

| Rang | Operatoren                                                                    |
|------|-------------------------------------------------------------------------------|
| 1    | `or`                                                                          |
| 2    | `and`                                                                         |
| 3    | `not`                                                                         |
| 4    | Vergleiche: `==` `!=` `=~` `!~` `<` `<=` `>` `>=`, `contains`, `startswith`, `endswith`, `in` und ihre `!`-Varianten |
| 5    | `+` `-`                                                                       |
| 6    | `*` `/` `%`                                                                   |
| 7    | vorangestelltes `-`                                                           |

`not a == b` bedeutet also `not (a == b)`, und `a or b and c` bedeutet `a or (b and c)`. Mit Klammern
lässt sich jede Reihenfolge erzwingen.

### Rechnen

| Ausdruck                  | Ergebnis                                         |
|---------------------------|--------------------------------------------------|
| Zahl `+ - * / %` Zahl     | Zahl, der breitere Typ gewinnt: `long` < `decimal` < `real` |
| `long / long`             | ganzzahlige Division, schneidet ab: `7 / 2` ist `3` |
| `string + string`         | aneinandergehängter Text                         |
| `datetime + timespan`     | `datetime`, ebenso mit `-`                       |
| `datetime - datetime`     | `timespan`                                       |
| `timespan + timespan`     | `timespan`, ebenso mit `-`                       |
| `-` Zahl oder Zeitspanne  | Vorzeichenwechsel                                |

Division oder Modulo durch 0 und ein Überlauf bei `long` brechen die Abfrage mit einem Fehler ab.

```mykusto
transactions
| extend net = amount / 1.19, label = purpose + " (" + tostring(amount) + ")", age = now() - bookedAt
```

### Vergleichen

| Operator               | Bedeutung                                                         |
|------------------------|-------------------------------------------------------------------|
| `==`, `!=`             | gleich, ungleich. Texte werden exakt verglichen.                  |
| `<`, `<=`, `>`, `>=`   | Ordnung. Texte werden zeichenweise nach Unicode-Code verglichen.  |
| `=~`, `!~`             | gleich, ungleich, ohne Beachtung der Groß-/Kleinschreibung        |
| `contains`             | Text enthält den Wert, ohne Beachtung der Groß-/Kleinschreibung   |
| `startswith`           | Text beginnt mit dem Wert, ohne Beachtung der Groß-/Kleinschreibung |
| `endswith`             | Text endet mit dem Wert, ohne Beachtung der Groß-/Kleinschreibung |
| `!contains`, `!startswith`, `!endswith` | das Gegenteil, ebenfalls ohne Beachtung der Groß-/Kleinschreibung |

Ein vorangestelltes `!` verneint den Operator: `!=`, `!~`, `!contains`, `!startswith`, `!endswith` und
`!in`.

`==`, `!=`, `=~`, `!~`, `in` und `!in` behandeln `null` wie einen gewöhnlichen Wert und liefern immer
`true` oder `false`: `purpose == null` prüft auf leer, `purpose != "abo"` trifft auch Zeilen ohne Zweck.
Die übrigen Vergleiche liefern bei leeren Werten `null`, etwa `null !contains "a"`. Mit dem Literal
`null` sind sie deshalb ein Fehler. Mehr dazu unter [Leere Werte](#leere-werte-null).

Zahlen verschiedener Typen lassen sich vergleichen: `amount > 100` mit `amount: decimal` ist in Ordnung.
Andere Typen müssen zueinander passen. `purpose > 5` ist ein Fehler.

### Logik

`and`, `or` und `not` verknüpfen Bedingungen vom Typ `bool`. `not` steht vor einer Bedingung und
verneint sie, typischerweise eine zusammengesetzte. Einzelne Vergleiche verneint man meist mit der
`!`-Variante:

```mykusto
transactions
| where not (purpose == "Kino" and amount > 10) and purpose !contains "miete" and purpose !in ("abo")
```

### in

`x in (a, b, c)` prüft, ob `x` einem der Werte gleicht. Statt einer Liste darf auch eine **Teilabfrage**
stehen, die genau eine Spalte liefert:

```mykusto
transactions
| where purpose in (categories | where budget > 100 | project purpose)
```

Die Teilabfrage muss der einzige Wert in der Klammer sein. Ihr Spaltentyp muss zu `x` passen.
`x !in (…)` ist das Gegenteil, mit Liste wie mit Teilabfrage.

### Funktionsaufrufe

Argumente werden **mit Namen** übergeben: `substring(text: purpose, start: 0, length: 5)`. Die
Reihenfolge der benannten Argumente ist egal. Nur bei Funktionen mit genau einem Parameter darf der Name
fehlen: `strlen(purpose)`, `ago(90d)`.

## Leere Werte (null)

`null` steht für „kein Wert“.

- **Gleichheit kennt `null`.** `==` und `!=` (ebenso `=~` und `!~`) behandeln `null` wie einen Wert:
  `null == null` ist `true`, `5 == null` ist `false`. Das Ergebnis ist nie `null`.
  - `purpose == null` und `purpose != null` prüfen auf leer bzw. nicht leer, gleichwertig zu
    `isnull(purpose)` und `isnotnull(purpose)`.
  - `purpose != "abo"` trifft auch Zeilen ohne Zweck.
  - Ein Parameter mit dem Wert `null` passt genau auf die leeren Werte.
- **`in` verhält sich wie mehrere `==`.** `x in (a, b)` entspricht `x == a or x == b`, also
  `null in (1, null)` ist `true` und `null !in (1, 2)` ist `true`. Das gilt auch für Teilabfragen.
- **Alles andere breitet `null` aus:**
  - Rechnen: `amount + null` ist `null`, ebenso `"a" + null`.
  - Ordnung und Textvergleiche: `<`, `<=`, `>`, `>=`, `contains`, `startswith`, `endswith` und ihre
    `!`-Varianten liefern `null`, wenn eine Seite leer ist. Mit dem Literal `null` sind sie ein Fehler.
  - `and`/`or` folgen der dreiwertigen Logik: `false and null` ist `false`, `true or null` ist `true`,
    sonst `null`. `not null` ist `null`.
- `where` behält nur Zeilen, deren Bedingung `true` ist. `null` fällt also heraus.
- Beim Sortieren stehen leere Werte aufsteigend am Ende und absteigend am Anfang.
- Aggregationen wie `sum`, `avg`, `min`, `max` und `dcount` überspringen leere Werte. `count()` zählt Zeilen.
- Bei `join` finden leere Schlüssel nie einen Partner.

```mykusto
transactions
| extend known = coalesce(value: purpose, otherwise: "(ohne Zweck)")
| where amount != null and purpose != "abo"
```

## Abfrageoperatoren

### where

Behält die Zeilen, für die die Bedingung `true` ist.

```mykusto
transactions | where amount >= 50 and purpose startswith "Miete"
```

### project

Wählt Spalten aus, benennt sie um oder berechnet neue. Danach gibt es nur noch diese Spalten, in dieser
Reihenfolge. Berechnete Spalten brauchen einen Namen.

```mykusto
transactions | project purpose, amount, month = startofmonth(bookedAt)
```

### project-away

Entfernt Spalten, alle anderen bleiben.

```mykusto
transactions | project-away bookedAt
```

### project-rename

Benennt Spalten um, in der Form `neu = alt`. Die Reihenfolge bleibt erhalten.

```mykusto
transactions | project-rename what = purpose, when = bookedAt
```

### extend

Fügt berechnete Spalten hinzu oder überschreibt bestehende. Spätere Ausdrücke sehen die früheren aus
demselben `extend`:

```mykusto
transactions
| extend net = amount / 1.19, tax = amount - net
```

### summarize

Fasst Zeilen zu Gruppen zusammen. Vor `by` stehen die Aggregationen, nach `by` die Gruppierung. Ohne
`by` entsteht genau eine Zeile.

```mykusto
transactions
| summarize n = count(), total = sum(value: amount), avg(value: amount) by purpose, month = startofmonth(bookedAt)
```

Ohne eigenen Namen heißt eine Aggregation wie ihre Funktion: `count()` wird zu `count`. Mit einer Spalte
als Argument kommt deren Name dazu: `avg(value: amount)` wird zu `avg_amount`. Aggregationen dürfen in
Ausdrücken stehen, zum Beispiel `share = sum(value: amount) / count()`. Spalten außerhalb einer
Aggregation sind dort aber nicht erlaubt. Gruppierungen über Zeit baut man mit `bin`:

```mykusto
transactions
| summarize total = sum(value: amount) by day = bin(value: bookedAt, size: 1d)
| sort by day
```

### distinct

Liefert die verschiedenen Kombinationen der angegebenen Spalten.

```mykusto
transactions | distinct purpose
```

### count

Liefert eine Zeile mit der Spalte `count`, der Anzahl der Zeilen.

```mykusto
transactions | where amount > 100 | count
```

### sort

Sortiert nach einem oder mehreren Schlüsseln. Standard ist **aufsteigend** (`asc`), mit `desc` absteigend.
Texte werden nach Unicode-Code sortiert, also Großbuchstaben vor Kleinbuchstaben.

```mykusto
transactions | sort by purpose, amount desc
```

### take

Behält die ersten `n` Zeilen. `n` ist eine ganze Zahl oder ein `let`-Name dafür.

```mykusto
transactions | sort by bookedAt desc | take 20
```

### top

Kurzform für `sort` und `take`. Standard ist hier **absteigend**.

```mykusto
transactions | top 3 by amount
```

### join

Verknüpft jede Zeile mit den passenden Zeilen einer zweiten Tabelle oder Abfrage. `join` und
`join inner` liefern nur Zeilen mit Partner. `join left` behält alle linken Zeilen und füllt die rechten
Spalten dann leer.

Die Schlüssel stehen nach `on`: entweder ein Spaltenname, der auf beiden Seiten gleich heißt, oder
`links == rechts`. Mehrere Schlüssel trennt ein Komma.

```mykusto
transactions
| join left (categories | project purpose, category) on purpose
| summarize total = sum(value: amount) by category
```

Das Ergebnis enthält alle linken und alle rechten Spalten. Kommt ein rechter Name links schon vor, erhält
er eine Nummer: `purpose1`.

### union

Hängt die Zeilen einer zweiten Tabelle oder Abfrage an. Spalten mit gleichem Namen werden
zusammengeführt und müssen zueinander passen. Spalten, die nur auf einer Seite vorkommen, bleiben auf der
anderen leer. Eine Reihenfolge der Zeilen ist danach nicht garantiert; wer eine braucht, sortiert.

```mykusto
transactions
| project what = purpose, amount
| union (categories | project what = category, amount = budget)
```

## let

`let` gibt einem Wert oder einer Abfrage einen Namen. Jedes `let` endet mit `;`, alle stehen vor der
eigentlichen Abfrage.

```mykusto
let minimum = 100;
let since = ago(30d);
let large = transactions | where amount > minimum and bookedAt > since;
large
| join (categories | project purpose, category) on purpose
| summarize total = sum(value: amount) by category
```

- Ein **Wert** (`let minimum = 100;`) ist in jedem Ausdruck verwendbar. Er darf keine Spalten enthalten,
  aber Parameter, Funktionen und frühere `let`-Namen.
- Eine **Abfrage** (`let large = transactions | ...;`) steht überall, wo eine Tabelle stehen kann: als
  Quelle, bei `join`, bei `union` und in Teilabfragen wie `x in (large | project purpose)`.
- Ein `let` sieht nur die Namen, die **vor** ihm definiert sind.
- Ein Name darf nur einmal definiert werden und nicht wie eine Tabelle heißen.
- Heißt eine Spalte wie ein `let`-Wert, gewinnt die **Spalte**.

## Funktionen

### Text

| Funktion                                         | Ergebnis                                                         |
|--------------------------------------------------|------------------------------------------------------------------|
| `strlen(text)`                                   | Anzahl der Zeichen                                               |
| `substring(text:, start:, length:)`              | Teiltext ab `start` (bei 0 beginnend). Ohne `length` bis zum Ende. |
| `tolower(text)`, `toupper(text)`                 | Klein- bzw. Großbuchstaben                                       |
| `trim(text)`                                     | ohne Leerzeichen am Anfang und Ende                              |
| `replace(text:, find:, with:)`                   | alle Vorkommen von `find` ersetzt, Groß-/Kleinschreibung zählt   |
| `isempty(value)`, `isnotempty(value)`            | Text ist `null` oder `""` bzw. keins von beidem                  |

### Zahlen

| Funktion                    | Ergebnis                                                                    |
|-----------------------------|-----------------------------------------------------------------------------|
| `abs(value)`                | Betrag                                                                      |
| `round(value:, digits:)`    | kaufmännisch gerundet, ohne `digits` auf ganze Zahlen. Negative `digits` runden auf Zehner, Hunderter usw. |

### Zeit

| Funktion                                         | Ergebnis                                                 |
|--------------------------------------------------|----------------------------------------------------------|
| `now()`                                          | aktueller Zeitpunkt (UTC)                                |
| `ago(value)`                                     | `now()` minus Zeitspanne, z. B. `ago(90d)`               |
| `startofday`, `startofweek`, `startofmonth`, `startofyear` | Beginn des Tages, der Woche (Montag), des Monats, des Jahres |
| `getyear`, `getmonth`, `dayofmonth`              | Jahr, Monat (1–12), Tag im Monat (1–31) als `long`       |
| `bin(value:, size:)`                             | abgerundet auf ein Vielfaches von `size`: Zeitpunkt mit Zeitspanne oder Zahl mit Zahl |
| `format_datetime(value:, format:)`               | Zeitpunkt als Text, z. B. `"yyyy-MM"` → `2026-03`        |

`bin` eignet sich für feste Spannen wie `1d` oder `15m`. Für Kalendereinheiten nimmt man die
`startof…`-Funktionen: Ein Monat hat keine feste Länge, `bin(value: bookedAt, size: 30d)` liefert
deshalb keine Kalendermonate.

`format_datetime` kennt die Platzhalter `yyyy`, `MM`, `dd`, `HH`, `mm` und `ss`, alle anderen
Buchstaben sind ein Fehler. Satz- und Leerzeichen werden übernommen, etwa bei `"dd.MM.yyyy HH:mm"`:

```mykusto
transactions
| summarize total = sum(value: amount) by month = startofmonth(bookedAt)
| extend label = format_datetime(value: month, format: "MM/yyyy")
```

### Allgemein

| Funktion                                  | Ergebnis                                                             |
|-------------------------------------------|----------------------------------------------------------------------|
| `isnull(value)`, `isnotnull(value)`       | Wert ist leer bzw. nicht leer                                        |
| `coalesce(value:, otherwise:)`            | `value`, falls nicht leer, sonst `otherwise`                         |
| `iff(condition:, then:, else:)`           | `then`, wenn die Bedingung `true` ist, sonst `else`, auch bei `null` |
| `tostring(value)`                         | Wert als Text                                                        |
| `tolong(value)`                           | Text oder Zahl als ganze Zahl, Nachkommastellen werden abgeschnitten |
| `todecimal(value)`, `toreal(value)`       | Text oder Zahl als Dezimal- bzw. Gleitkommazahl                      |

`tolong(2.7)` ist `2` und `tolong(-2.7)` ist `-2`, wie bei einem Cast in C#. Ein Text, der sich nicht
umwandeln lässt, ergibt `null`: `tolong("abc")`, `tolong("2.7")` und `todecimal("x")` sind leer. Damit bricht
eine einzelne kaputte Zeile nicht die ganze Abfrage ab. Wer solche Zeilen finden will, filtert mit
`isnull(tolong(text))`. Leerzeichen am Anfang und Ende werden ignoriert, Exponenten wie `1e3` sind bei
`todecimal` und `toreal` erlaubt.

### Aggregationen

Diese Funktionen gibt es nur in `summarize`:

| Funktion       | Ergebnis                                   |
|----------------|--------------------------------------------|
| `count()`      | Anzahl der Zeilen                          |
| `sum(value)`   | Summe                                      |
| `avg(value)`   | Mittelwert, bei ganzen Zahlen als `decimal` |
| `min(value)`, `max(value)` | kleinster bzw. größter Wert    |
| `dcount(value)` | Anzahl verschiedener Werte                |

## Parameter

Werte, die die Anwendung beim Ausführen übergibt, beginnen mit `@`. Welche es gibt und welchen Typ sie
haben, legt die Anwendung fest. Parameter werden nie in den Abfragetext eingesetzt, sondern immer
getrennt übergeben.

```mykusto
transactions
| where amount > @minAmount and bookedAt > @since
```

## Funktionen der Anwendung

Die Anwendung kann eigene Funktionen anbieten. Manche arbeiten auf einzelnen Werten wie die eingebauten.
Andere arbeiten auf der ganzen Tabelle und stehen dann wie ein Operator hinter `|`. Die Vervollständigung
im Editor zeigt, welche es gibt. Im Testmodell sind das etwa:

```mykusto
transactions
| dedupe()
| render(title: "Buchungen")
```

Eine solche Funktion kann eine Tabelle liefern, dann darf es danach weitergehen. Sie kann aber auch ein
Ergebnis eigener Art liefern, etwa ein Diagramm. Dann muss sie am Ende stehen.

### Tabellen als Argumente

Parameter einer Funktion können auch **Tabellen** erwarten. Als Argument steht dann ein `let`-Name, eine
Tabelle oder eine Abfrage in Klammern. Jede dieser Abfragen läuft so weit wie möglich als SQL, die
Funktion bekommt die fertigen Tabellen.

Ein Parameter kann Spalten vorgeben. `trend` im Testmodell erwartet etwa
`table(day: datetime, total: decimal)`, die Signaturhilfe zeigt das an. Fehlt eine dieser Spalten oder
passt ihr Typ nicht, ist das ein Fehler. Weitere Spalten und eine andere Reihenfolge sind erlaubt:

```mykusto
let daily = transactions | summarize total = sum(value: amount) by day = startofday(bookedAt);
trend(data: daily, title: "Umsatz")
```

Darüber hinaus kann eine Funktion eigene Regeln prüfen, etwa „genau eine Spalte“. Auch diese Fehler
erscheinen schon beim Schreiben im Editor.

### Ergebnisse als Argumente

Parameter können auch das **Ergebnis einer anderen Funktion** erwarten, etwa eine Kachel vom Typ `Kpi`.
So entstehen Bausteine: Eine Funktion beschreibt ein Element mit all seinen Optionen, eine andere setzt
mehrere davon zusammen. Was zusammengehört, steht zusammen, und der Editor zeigt zu jedem Baustein
seine Optionen:

```mykusto
let total = transactions | summarize total = sum(value: amount);
let budget = categories | summarize budget = sum(value: budget);
kpis(
    first: kpi(value: total, title: "Umsatz", negative: "red", positive: "green"),
    second: kpi(value: budget, title: "Budget", subtitle: "alle Kategorien"),
    third: kpi(value: (users | count), title: "Nutzer"))
```

Ein Baustein lässt sich auch mit `let` benennen: `let tile = kpi(...);` und später `kpis(first: tile)`.
Steht an einer Stelle etwas anderes als der erwartete Typ, etwa eine Zahl statt einer Kachel, ist das ein
Fehler. Was die letzte Funktion zurückgibt, ist das Ergebnis des Skripts.

### Funktionen als Quelle

Eine Funktion, die eine Tabelle liefert, kann auch am Anfang stehen, wie eine Tabelle:

```mykusto
sequence(count: 10)
| where value % 2 == 0
```

Ein Skript darf auch mit einem einfachen Wert enden. Sein Ergebnis ist dann dieser Wert:

```mykusto
let minimum = 100;
minimum * 2
```

## Ausführung

Eine Abfrage läuft so weit wie möglich als SQL in der Datenbank, der Rest im Arbeitsspeicher. Wo die
Grenze liegt, entscheidet MyKusto selbst. Bedingungen werden dabei möglichst weit nach vorn gezogen, und
nicht benötigte Spalten werden gar nicht erst gelesen. Das Ergebnis ist in beiden Fällen dasselbe.
Die Regeln dieser Beschreibung gelten unabhängig davon, wo ein Teil ausgeführt wird.

Die Anwendung kann Grenzen setzen: höchstens so viele Ergebniszeilen, höchstens so viele gelesene Zeilen
aus der Datenbank, eine maximale Laufzeit. Wird eine Grenze überschritten, bricht die Abfrage mit einer
Meldung ab und liefert nicht stillschweigend ein abgeschnittenes Ergebnis.

## Unterschiede zu KQL

Wer KQL kennt, sollte vor allem diese Unterschiede beachten:

- **Benannte Argumente** sind Pflicht, außer bei Funktionen mit genau einem Parameter:
  `substring(text: s, start: 1)` statt `substring(s, 1)`.
- Die Varianten `!in`, `!contains`, `!startswith` und `!endswith` gibt es wie in KQL. `!has` und die
  übrigen Varianten fehlen, weil es die Operatoren selbst nicht gibt.
- **`==`, `!=` und `in` sind nullsicher**, anders als in SQL: `x == null` prüft auf leer, und
  `x != "a"` trifft auch leere Werte.
- **`sort` sortiert standardmäßig aufsteigend.** `top` sortiert weiterhin absteigend.
- **Berechnete Gruppierungen brauchen einen Namen**: `by day = bin(value: bookedAt, size: 1d)` statt
  `by bin(bookedAt, 1d)`. Kusto erfindet hier einen Namen, wir nicht. Eine einfache Spalte wie
  `by purpose` behält ihren Namen.
- `contains`, `startswith` und `endswith` ignorieren die Groß-/Kleinschreibung. Varianten mit `_cs` gibt es nicht.
- `let` kennt nur Werte und Abfragen, keine selbst definierten Funktionen.
- `x in (...)` mit Teilabfrage verlangt genau eine Spalte.
- `join` hat nur `inner` (Standard) und `left`.
- Zeitpunkte sind immer UTC.
