# MyKusto – Language Reference

MyKusto is a query language modeled on KQL (Kusto Query Language). A script consists of any number of
[`let`](#let) lines followed by a final expression. The value of that expression is the
result: usually a table, but it can also be a single value or the result of an
[application function](#application-functions), such as a chart. A typical query starts with a
table. Its rows then flow through a chain of operators separated by `|`:

```mykusto
transactions
| where amount > 100 and bookedAt > ago(90d)
| summarize total = sum(value: amount) by purpose
| sort by total desc
| take 10
```

Each step receives a table and passes a table on. The application defines which tables and columns
exist. The examples here use these tables:

| Table          | Columns                                                     |
|----------------|-------------------------------------------------------------|
| `transactions` | `amount: decimal`, `purpose: string`, `bookedAt: datetime`  |
| `categories`   | `purpose: string`, `category: string`, `budget: long`       |
| `users`        | `name: string`                                              |

## Contents

1. [Basics](#basics)
2. [Data types and literals](#data-types-and-literals)
3. [Expressions and operators](#expressions-and-operators)
4. [Null values](#null-values)
5. [Query operators](#query-operators)
6. [let](#let)
7. [Functions](#functions)
8. [Parameters](#parameters)
9. [Application functions](#application-functions)
10. [Execution](#execution)
11. [Differences from KQL](#differences-from-kql)

## Basics

- **Case** matters for keywords, tables, columns and functions: `where`, not `Where`.
- **Names** start with a letter or `_` and consist of letters, digits and `_`.
- **Comments** start with `//` and run to the end of the line.
- **Whitespace and line breaks** are free-form. By convention each operator goes on its own line, starting with `|`.
- **Parentheses** group a query, for example as a source: `(transactions | where amount > 0) | take 5`.

```mykusto
// The five largest transactions
transactions
| top 5 by amount
```

## Data types and literals

| Type       | Meaning                                     | Literals                                        |
|------------|---------------------------------------------|-------------------------------------------------|
| `long`     | Integer, 64 bit                             | `42`, `0`                                       |
| `decimal`  | Decimal number, exact                       | `9.99`, `0.5`                                   |
| `real`     | Floating-point number                       | no literal, produced by `toreal(...)`           |
| `string`   | Text                                        | `"Miete"`, `'abo'`                              |
| `bool`     | Boolean                                     | `true`, `false`                                 |
| `datetime` | Point in time, always UTC                   | `datetime(2026-01-31)`, `datetime(2026-01-31 12:30)` |
| `timespan` | Timespan                                    | `90d`, `12h`, `30m`, `10s`, `250ms`, `1.5h`     |

Every type has the null value `null`.

**Numbers.** A number without a decimal point is a `long`, one with a decimal point is a `decimal`.
Negative numbers are written with a leading minus: `-5`. Exponents such as `1e3` are not supported.

**Strings.** Strings are enclosed in double or single quotes. A backslash starts an escape
sequence: `\n` (line break), `\t` (tab), `\r`, `\"`, `\'` and `\\`.

**Datetimes.** `datetime(...)` accepts `YYYY-MM-DD`, optionally with a time `HH:mm`, `HH:mm:ss` or
with fractional seconds. Date and time are separated by a space or `T`. All datetimes are UTC.

**Timespans.** A timespan consists of a number and a unit: `d` (days), `h` (hours),
`m` (minutes), `s` (seconds), `ms` (milliseconds). The number may have decimals: `1.5h`.

## Expressions and operators

### Precedence

From loosest to tightest binding:

| Rank | Operators                                                                     |
|------|-------------------------------------------------------------------------------|
| 1    | `or`                                                                          |
| 2    | `and`                                                                         |
| 3    | `not`                                                                         |
| 4    | Comparisons: `==` `!=` `=~` `!~` `<` `<=` `>` `>=`, `contains`, `startswith`, `endswith`, `in` and their `!` variants |
| 5    | `+` `-`                                                                       |
| 6    | `*` `/` `%`                                                                   |
| 7    | unary `-`                                                                     |

So `not a == b` means `not (a == b)`, and `a or b and c` means `a or (b and c)`. Use parentheses
to force any other order.

### Arithmetic

| Expression                | Result                                           |
|---------------------------|--------------------------------------------------|
| number `+ - * / %` number | number, the wider type wins: `long` < `decimal` < `real` |
| `long / long`             | integer division, truncates: `7 / 2` is `3`      |
| `string + string`         | concatenated text                                |
| `datetime + timespan`     | `datetime`, likewise with `-`                    |
| `datetime - datetime`     | `timespan`                                       |
| `timespan + timespan`     | `timespan`, likewise with `-`                    |
| `-` number or timespan    | negation                                         |

Division or modulo by 0 and `long` overflow abort the query with an error.

```mykusto
transactions
| extend net = amount / 1.19, label = purpose + " (" + tostring(amount) + ")", age = now() - bookedAt
```

### Comparison

| Operator               | Meaning                                                           |
|------------------------|-------------------------------------------------------------------|
| `==`, `!=`             | equal, not equal. Strings are compared exactly.                   |
| `<`, `<=`, `>`, `>=`   | ordering. Strings are compared character by character by Unicode code point. |
| `=~`, `!~`             | equal, not equal, case-insensitive                                |
| `contains`             | text contains the value, case-insensitive                         |
| `startswith`           | text starts with the value, case-insensitive                      |
| `endswith`             | text ends with the value, case-insensitive                        |
| `!contains`, `!startswith`, `!endswith` | the opposite, also case-insensitive              |

A leading `!` negates the operator: `!=`, `!~`, `!contains`, `!startswith`, `!endswith` and
`!in`.

`==`, `!=`, `=~`, `!~`, `in` and `!in` treat `null` like an ordinary value and always return
`true` or `false`: `purpose == null` checks for null, `purpose != "abo"` also matches rows without a purpose.
The other comparisons return `null` for null values, for example `null !contains "a"`. Using them with the
literal `null` is therefore an error. See [Null values](#null-values) for details.

Numbers of different types can be compared: `amount > 100` with `amount: decimal` is fine.
Other types must be compatible. `purpose > 5` is an error.

### Logic

`and`, `or` and `not` combine conditions of type `bool`. `not` precedes a condition and
negates it, typically a compound one. Single comparisons are usually negated with the
`!` variant:

```mykusto
transactions
| where not (purpose == "Kino" and amount > 10) and purpose !contains "miete" and purpose !in ("abo")
```

### in

`x in (a, b, c)` checks whether `x` equals one of the values. Instead of a list, a **subquery**
that returns exactly one column is also allowed:

```mykusto
transactions
| where purpose in (categories | where budget > 100 | project purpose)
```

The subquery must be the only value inside the parentheses. Its column type must be compatible with `x`.
`x !in (…)` is the opposite, with a list as well as with a subquery.

### Function calls

Arguments are passed **by name**: `substring(text: purpose, start: 0, length: 5)`. The
order of named arguments does not matter. Only for functions with exactly one parameter may the name
be omitted: `strlen(purpose)`, `ago(90d)`.

## Null values

`null` means "no value".

- **Equality knows `null`.** `==` and `!=` (as well as `=~` and `!~`) treat `null` like a value:
  `null == null` is `true`, `5 == null` is `false`. The result is never `null`.
  - `purpose == null` and `purpose != null` check for null and not null, equivalent to
    `isnull(purpose)` and `isnotnull(purpose)`.
  - `purpose != "abo"` also matches rows without a purpose.
  - A parameter with the value `null` matches exactly the null values.
- **`in` behaves like several `==`.** `x in (a, b)` is equivalent to `x == a or x == b`, so
  `null in (1, null)` is `true` and `null !in (1, 2)` is `true`. This also applies to subqueries.
- **Everything else propagates `null`:**
  - Arithmetic: `amount + null` is `null`, and so is `"a" + null`.
  - Ordering and string comparisons: `<`, `<=`, `>`, `>=`, `contains`, `startswith`, `endswith` and their
    `!` variants return `null` if either side is null. Using them with the literal `null` is an error.
  - `and`/`or` follow three-valued logic: `false and null` is `false`, `true or null` is `true`,
    otherwise `null`. `not null` is `null`.
- `where` keeps only rows whose condition is `true`. So `null` is filtered out.
- When sorting, null values come last in ascending order and first in descending order.
- Aggregations such as `sum`, `avg`, `min`, `max` and `dcount` skip null values. `count()` counts rows.
- In a `join`, null keys never find a match.

```mykusto
transactions
| extend known = coalesce(value: purpose, otherwise: "(no purpose)")
| where amount != null and purpose != "abo"
```

## Query operators

### where

Keeps the rows for which the condition is `true`.

```mykusto
transactions | where amount >= 50 and purpose startswith "Miete"
```

### project

Selects, renames or computes columns. Afterwards only these columns exist, in this
order. Computed columns need a name.

```mykusto
transactions | project purpose, amount, month = startofmonth(bookedAt)
```

### project-away

Removes columns, all others remain.

```mykusto
transactions | project-away bookedAt
```

### project-rename

Renames columns, in the form `new = old`. The column order is preserved.

```mykusto
transactions | project-rename what = purpose, when = bookedAt
```

### extend

Adds computed columns or overwrites existing ones. Later expressions see the earlier ones from
the same `extend`:

```mykusto
transactions
| extend net = amount / 1.19, tax = amount - net
```

### summarize

Groups rows. The aggregations come before `by`, the grouping after `by`. Without
`by` the result is exactly one row.

```mykusto
transactions
| summarize n = count(), total = sum(value: amount), avg(value: amount) by purpose, month = startofmonth(bookedAt)
```

Without an explicit name, an aggregation is named after its function: `count()` becomes `count`. With a column
as argument, its name is appended: `avg(value: amount)` becomes `avg_amount`. Aggregations may appear in
expressions, for example `share = sum(value: amount) / count()`. Columns outside an
aggregation are not allowed there, though. Group by time with `bin`:

```mykusto
transactions
| summarize total = sum(value: amount) by day = bin(value: bookedAt, size: 1d)
| sort by day
```

### distinct

Returns the distinct combinations of the given columns.

```mykusto
transactions | distinct purpose
```

### count

Returns one row with the column `count`, the number of rows.

```mykusto
transactions | where amount > 100 | count
```

### sort

Sorts by one or more keys. The default is **ascending** (`asc`), `desc` sorts descending.
Strings are sorted by Unicode code point, so uppercase letters come before lowercase letters.

```mykusto
transactions | sort by purpose, amount desc
```

### take

Keeps the first `n` rows. `n` is an integer or a `let` name for one.

```mykusto
transactions | sort by bookedAt desc | take 20
```

### top

Shorthand for `sort` and `take`. Here the default is **descending**.

```mykusto
transactions | top 3 by amount
```

### join

Combines each row with the matching rows of a second table or query. `join` and
`join inner` return only rows with a match. `join left` keeps all left rows and fills the right
columns with null values.

The keys follow `on`: either a column name that is the same on both sides, or
`left == right`. Multiple keys are separated by commas.

```mykusto
transactions
| join left (categories | project purpose, category) on purpose
| summarize total = sum(value: amount) by category
```

The result contains all left and all right columns. If a right column name already exists on the left, it gets
a number: `purpose1`.

### union

Appends the rows of a second table or query. Columns with the same name are
merged and must be compatible. Columns that exist on only one side are null on the
other. The row order afterwards is not guaranteed; sort if you need one.

```mykusto
transactions
| project what = purpose, amount
| union (categories | project what = category, amount = budget)
```

## let

`let` gives a name to a value or a query. Each `let` ends with `;`, and all of them come before the
actual query.

```mykusto
let minimum = 100;
let since = ago(30d);
let large = transactions | where amount > minimum and bookedAt > since;
large
| join (categories | project purpose, category) on purpose
| summarize total = sum(value: amount) by category
```

- A **value** (`let minimum = 100;`) can be used in any expression. It must not contain columns,
  but may use parameters, functions and earlier `let` names.
- A **query** (`let large = transactions | ...;`) can appear wherever a table can: as a
  source, in `join`, in `union` and in subqueries such as `x in (large | project purpose)`.
- A `let` only sees the names defined **before** it.
- A name can be defined only once and must not be the name of a table.
- If a column has the same name as a `let` value, the **column** wins.

`let` stores the query, not its result, like an `IQueryable` in C#. Nothing runs when the `let` is
defined. Each use runs the query again, and anything added afterwards (`where`, `summarize`, ...)
becomes part of that query and can still run in the database. A `let` that the final expression
never uses does not run at all.

## Functions

### Text

| Function                                         | Result                                                           |
|--------------------------------------------------|------------------------------------------------------------------|
| `strlen(text)`                                   | number of characters                                             |
| `substring(text:, start:, length:)`              | substring from `start` (zero-based). Without `length` to the end. |
| `tolower(text)`, `toupper(text)`                 | lowercase or uppercase                                           |
| `trim(text)`                                     | without leading and trailing spaces                              |
| `replace(text:, find:, with:)`                   | all occurrences of `find` replaced, case-sensitive               |
| `isempty(value)`, `isnotempty(value)`            | text is `null` or `""`, or neither                               |

### Numbers

| Function                    | Result                                                                      |
|-----------------------------|-----------------------------------------------------------------------------|
| `abs(value)`                | absolute value                                                              |
| `round(value:, digits:)`    | rounded half away from zero, to integers without `digits`. Negative `digits` round to tens, hundreds and so on. |

### Time

| Function                                         | Result                                                   |
|--------------------------------------------------|----------------------------------------------------------|
| `now()`                                          | current point in time (UTC)                              |
| `ago(value)`                                     | `now()` minus a timespan, e.g. `ago(90d)`                |
| `startofday`, `startofweek`, `startofmonth`, `startofyear` | start of the day, week (Monday), month, year   |
| `getyear`, `getmonth`, `dayofmonth`              | year, month (1–12), day of month (1–31) as `long`        |
| `bin(value:, size:)`                             | rounded down to a multiple of `size`: datetime with timespan or number with number |
| `format_datetime(value:, format:)`               | datetime as text, e.g. `"yyyy-MM"` → `2026-03`           |

`bin` suits fixed spans such as `1d` or `15m`. For calendar units, use the
`startof…` functions: a month has no fixed length, so `bin(value: bookedAt, size: 30d)` does not
return calendar months.

`format_datetime` supports the placeholders `yyyy`, `MM`, `dd`, `HH`, `mm` and `ss`; any other
letter is an error. Punctuation and spaces are copied as is, for example in `"dd.MM.yyyy HH:mm"`:

```mykusto
transactions
| summarize total = sum(value: amount) by month = startofmonth(bookedAt)
| extend label = format_datetime(value: month, format: "MM/yyyy")
```

### General

| Function                                  | Result                                                               |
|-------------------------------------------|----------------------------------------------------------------------|
| `isnull(value)`, `isnotnull(value)`       | value is null or not null                                            |
| `coalesce(value:, otherwise:)`            | `value` if not null, otherwise `otherwise`                           |
| `iff(condition:, then:, else:)`           | `then` if the condition is `true`, otherwise `else`, also for `null` |
| `tostring(value)`                         | value as text                                                        |
| `tolong(value)`                           | text or number as an integer, decimals are truncated                 |
| `todecimal(value)`, `toreal(value)`       | text or number as a decimal or floating-point number                 |

`tolong(2.7)` is `2` and `tolong(-2.7)` is `-2`, as with a cast in C#. Text that cannot be
converted yields `null`: `tolong("abc")`, `tolong("2.7")` and `todecimal("x")` are null. This way a single
broken row does not abort the whole query. To find such rows, filter with
`isnull(tolong(text))`. Leading and trailing spaces are ignored, and exponents such as `1e3` are allowed for
`todecimal` and `toreal`.

### Aggregations

These functions are only available in `summarize`:

| Function       | Result                                     |
|----------------|--------------------------------------------|
| `count()`      | number of rows                             |
| `sum(value)`   | sum                                        |
| `avg(value)`   | average, as `decimal` for integers         |
| `min(value)`, `max(value)` | smallest or largest value      |
| `dcount(value)` | number of distinct values                 |

## Parameters

Values passed in by the application at execution time start with `@`. The application defines which
ones exist and their types. Parameters are never inserted into the query text; they are always
passed separately.

```mykusto
transactions
| where amount > @minAmount and bookedAt > @since
```

## Application functions

The application can provide its own functions. Some work on single values like the built-in ones.
Others work on the whole table and then follow `|` like an operator. Completion
in the editor shows which ones exist. In the test model these include:

```mykusto
transactions
| dedupe()
| render(title: "Transactions")
```

Such a function can return a table, in which case the query can continue. It can also return a
result of its own kind, such as a chart. Then it must come last.

### Tables as arguments

Function parameters can also expect **tables**. The argument is then a `let` name, a
table or a query in parentheses. Each of these queries runs as SQL as far as possible, and the
function receives the finished tables.

A parameter can require columns. `trend` in the test model, for example, expects
`table(day: datetime, total: decimal)`, and signature help shows this. If one of these columns is missing or
its type does not match, that is an error. Additional columns and a different order are allowed:

```mykusto
let daily = transactions | summarize total = sum(value: amount) by day = startofday(bookedAt);
trend(data: daily, title: "Revenue")
```

A function can also check its own rules, such as "exactly one column". These errors, too,
appear in the editor while typing.

### Results as arguments

Parameters can also expect the **result of another function**, such as a tile of type `Kpi`.
This gives you building blocks: one function describes an element with all its options, another combines
several of them. What belongs together stays together, and the editor shows the options for each
building block:

```mykusto
let total = transactions | summarize total = sum(value: amount);
let budget = categories | summarize budget = sum(value: budget);
kpis(
    first: kpi(value: total, title: "Revenue", negative: "red", positive: "green"),
    second: kpi(value: budget, title: "Budget", subtitle: "all categories"),
    third: kpi(value: (users | count), title: "Users"))
```

A building block can also be named with `let`: `let tile = kpi(...);` and later `kpis(first: tile)`.
If something other than the expected type appears, such as a number instead of a tile, that is an
error. Whatever the last function returns is the result of the script.

### Functions as a source

A function that returns a table can also come first, like a table:

```mykusto
sequence(count: 10)
| where value % 2 == 0
```

A script can also end with a simple value. Its result is then that value:

```mykusto
let minimum = 100;
minimum * 2
```

## Execution

A query runs as SQL in the database as far as possible, and the rest in memory. MyKusto decides
where the boundary lies. Conditions are pushed as far forward as possible, and
columns that are not needed are never read. The result is the same either way.
The rules in this reference apply regardless of where a part is executed.

The application can set limits: a maximum number of result rows, a maximum number of rows read
from the database, a maximum run time. If a limit is exceeded, the query aborts with a
message rather than silently returning a truncated result.

## Differences from KQL

If you know KQL, note these differences in particular:

- **Named arguments** are required, except for functions with exactly one parameter:
  `substring(text: s, start: 1)` instead of `substring(s, 1)`.
- The variants `!in`, `!contains`, `!startswith` and `!endswith` exist as in KQL. `!has` and the
  other variants are missing because the operators themselves do not exist.
- **`==`, `!=` and `in` are null-safe**, unlike in SQL: `x == null` checks for null, and
  `x != "a"` also matches null values.
- **`sort` sorts ascending by default.** `top` still sorts descending.
- **Computed groupings need a name**: `by day = bin(value: bookedAt, size: 1d)` instead of
  `by bin(bookedAt, 1d)`. Kusto makes up a name here, we don't. A plain column such as
  `by purpose` keeps its name.
- `contains`, `startswith` and `endswith` are case-insensitive. There are no `_cs` variants.
- `let` supports only values and queries, not user-defined functions.
- `x in (...)` with a subquery requires exactly one column.
- `join` supports only `inner` (default) and `left`.
- Datetimes are always UTC.
