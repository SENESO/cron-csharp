# cron-csharp

Cron expressions for .NET: parse the classic 5-field format and compute the next occurrences, with explicit, documented daylight-saving behavior. Zero dependencies.

[![ci](https://github.com/SENESO/cron-csharp/actions/workflows/ci.yml/badge.svg)](https://github.com/SENESO/cron-csharp/actions/workflows/ci.yml)

## Quick start

```csharp
using Cron;

var cron = CronExpression.Parse("0 9 * * SUN-THU"); // 9 AM, Egyptian workweek
var cairo = TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo");

DateTimeOffset? next = cron.GetNext(DateTimeOffset.UtcNow, cairo);

foreach (var run in cron.GetNext(DateTimeOffset.UtcNow, 5, cairo))
    Console.WriteLine(run);
```

## Supported format

Five fields: `minute hour day-of-month month day-of-week`.

| Feature | Examples |
| --- | --- |
| Wildcard | `*` (and `?` in the two day fields) |
| Lists | `5,10,45` |
| Ranges | `9-17`, `MON-FRI` |
| Steps | `*/15`, `9-17/2` |
| Names | `JAN`-`DEC`, `SUN`-`SAT` (case-insensitive) |
| Sunday | both `0` and `7` |

## Semantics, stated precisely

- **`from` is exclusive.** `GetNext(t)` never returns `t` itself.
- **Day fields combine with OR.** When both day-of-month and day-of-week are restricted, a day matches when either does — the Vixie cron rule. When only one is restricted, it decides alone.
- **Spring-forward gaps.** An occurrence inside a DST gap lands on the first valid minute after the gap (02:30 on US spring-forward day fires at 03:00).
- **Fall-back overlaps.** An ambiguous occurrence fires once, at the earlier offset (EDT before EST).
- **Impossible schedules return null.** `0 0 31 2 *` can never fire; the search gives up after five years and returns null instead of looping forever.

## Guarantees and limits

- **5 fields only.** No seconds field, no `L` / `W` / `#` modifiers (Quartz extensions). Out of scope deliberately: the format above is the portable core every crontab shares.
- **Minute resolution.** Occurrences are whole minutes; seconds are truncated.
- **No state.** `CronExpression` is immutable and thread-safe; scheduling, persistence and misfire policies belong to whatever calls it.
- **Efficient search.** Fields advance at their own granularity (month, then day, then hour, then minute) instead of walking minute-by-minute, so `0 0 29 2 *` finds 2028-02-29 in microseconds.

## Demo

```
dotnet run --project demo/Cron.Demo
```

![demo](docs/cron-demo.png)

## Tests

```
dotnet test
```

Includes real DST transitions on `America/New_York`, the OR rule for day fields, leap-day schedules, and a table of malformed expressions that must throw.

![tests](docs/cron-tests.png)

## License

MIT — see [LICENSE](LICENSE).
