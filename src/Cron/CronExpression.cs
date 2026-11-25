using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Cron;

/// <summary>
/// A parsed 5-field cron expression (minute hour day-of-month month
/// day-of-week). Supports <c>*</c>, lists (<c>1,15</c>), ranges
/// (<c>1-5</c>), steps (<c>*/15</c>, <c>1-30/2</c>), and three-letter month
/// and weekday names. Day-of-week accepts 0-6 and 7 for Sunday, and
/// <c>?</c> as a synonym for <c>*</c> in the two day fields.
/// </summary>
public sealed class CronExpression
{
    private static readonly string[] MonthNames = { "JAN", "FEB", "MAR", "APR", "MAY", "JUN", "JUL", "AUG", "SEP", "OCT", "NOV", "DEC" };
    private static readonly string[] DayNames = { "SUN", "MON", "TUE", "WED", "THU", "FRI", "SAT" };

    private readonly int[] _minutes;
    private readonly int[] _hours;
    private readonly int[] _daysOfMonth;
    private readonly int[] _months;
    private readonly int[] _daysOfWeek;
    private readonly bool _domRestricted;
    private readonly bool _dowRestricted;
    private readonly string _text;

    private CronExpression(string text, int[] minutes, int[] hours, int[] daysOfMonth, int[] months, int[] daysOfWeek, bool domRestricted, bool dowRestricted)
    {
        _text = text;
        _minutes = minutes;
        _hours = hours;
        _daysOfMonth = daysOfMonth;
        _months = months;
        _daysOfWeek = daysOfWeek;
        _domRestricted = domRestricted;
        _dowRestricted = dowRestricted;
    }

    /// <summary>The expression text, as parsed.</summary>
    public override string ToString() => _text;

    /// <summary>Parses a 5-field cron expression.</summary>
    /// <exception cref="CronFormatException">The expression is malformed.</exception>
    public static CronExpression Parse(string expression)
    {
        if (expression is null)
            throw new ArgumentNullException(nameof(expression));

        var fields = expression.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (fields.Length != 5)
            throw new CronFormatException(expression, $"expected 5 fields (minute hour day-of-month month day-of-week), found {fields.Length}.");

        return new CronExpression(
            string.Join(' ', fields),
            ParseField(fields[0], 0, 59, names: null),
            ParseField(fields[1], 0, 23, names: null),
            ParseField(fields[2], 1, 31, names: null),
            ParseField(fields[3], 1, 12, MonthNames),
            ParseField(fields[4], 0, 7, DayNames).Select(d => d == 7 ? 0 : d).Distinct().OrderBy(d => d).ToArray(),
            IsRestricted(fields[2]),
            IsRestricted(fields[4]));
    }

    /// <summary>Parses a 5-field cron expression without throwing.</summary>
    public static bool TryParse(string expression, out CronExpression? cron)
    {
        try
        {
            cron = Parse(expression);
            return true;
        }
        catch (CronFormatException)
        {
            cron = null;
            return false;
        }
    }

    /// <summary>
    /// The first occurrence strictly after <paramref name="from"/>, evaluated
    /// in <paramref name="timeZone"/> (UTC when omitted). In a spring-forward
    /// gap the occurrence lands on the first valid minute after the gap; in a
    /// fall-back overlap the first (earlier-offset) occurrence wins. Returns
    /// null when no occurrence exists within five years (for example
    /// <c>0 0 31 2 *</c> — February never has a 31st).
    /// </summary>
    public DateTimeOffset? GetNext(DateTimeOffset from, TimeZoneInfo? timeZone = null)
    {
        var tz = timeZone ?? TimeZoneInfo.Utc;
        var wall = TimeZoneInfo.ConvertTime(from, tz).DateTime;
        wall = new DateTime(wall.Year, wall.Month, wall.Day, wall.Hour, wall.Minute, 0).AddMinutes(1);

        var deadline = wall.AddYears(5);
        while (wall < deadline)
        {
            if (Array.IndexOf(_months, wall.Month) < 0)
            {
                wall = new DateTime(wall.Year, wall.Month, 1).AddMonths(1);
                continue;
            }
            if (!DayMatches(wall))
            {
                wall = wall.Date.AddDays(1);
                continue;
            }
            var hour = FirstAtOrAfter(_hours, wall.Hour);
            if (hour < 0)
            {
                wall = wall.Date.AddDays(1);
                continue;
            }
            if (hour > wall.Hour)
            {
                wall = new DateTime(wall.Year, wall.Month, wall.Day, hour, 0, 0);
                continue;
            }
            var minute = FirstAtOrAfter(_minutes, wall.Minute);
            if (minute < 0)
            {
                wall = new DateTime(wall.Year, wall.Month, wall.Day, wall.Hour, 0, 0).AddHours(1);
                continue;
            }
            wall = new DateTime(wall.Year, wall.Month, wall.Day, wall.Hour, minute, 0);
            return ToInstant(wall, tz);
        }
        return null;
    }

    /// <summary>The next <paramref name="count"/> occurrences after <paramref name="from"/>.</summary>
    public IEnumerable<DateTimeOffset> GetNext(DateTimeOffset from, int count, TimeZoneInfo? timeZone = null)
    {
        if (count < 0)
            throw new ArgumentOutOfRangeException(nameof(count), count, "Count cannot be negative.");
        var next = GetNext(from, timeZone);
        for (var i = 0; i < count && next is not null; i++)
        {
            yield return next.Value;
            next = GetNext(next.Value, timeZone);
        }
    }

    private bool DayMatches(DateTime wall)
    {
        var dom = Array.IndexOf(_daysOfMonth, wall.Day) >= 0;
        var dow = Array.IndexOf(_daysOfWeek, (int)wall.DayOfWeek) >= 0;
        // The Vixie cron rule: when both day fields are restricted, a day
        // matches when EITHER does. When only one is restricted, it decides.
        if (_domRestricted && _dowRestricted)
            return dom || dow;
        if (_domRestricted)
            return dom;
        if (_dowRestricted)
            return dow;
        return true;
    }

    private static DateTimeOffset ToInstant(DateTime wall, TimeZoneInfo tz)
    {
        if (tz.IsInvalidTime(wall))
        {
            var t = wall;
            while (tz.IsInvalidTime(t))
                t = t.AddMinutes(1);
            return new DateTimeOffset(t, tz.GetUtcOffset(t));
        }
        if (tz.IsAmbiguousTime(wall))
        {
            var offsets = tz.GetAmbiguousTimeOffsets(wall);
            return new DateTimeOffset(wall, offsets.Max());
        }
        return new DateTimeOffset(wall, tz.GetUtcOffset(wall));
    }

    private static int FirstAtOrAfter(int[] values, int v)
    {
        foreach (var candidate in values)
        {
            if (candidate >= v)
                return candidate;
        }
        return -1;
    }

    private static bool IsRestricted(string field) =>
        field != "*" && field != "?";

    private static int[] ParseField(string field, int min, int max, string[]? names)
    {
        var values = new SortedSet<int>();
        foreach (var part in field.Split(','))
        {
            if (part.Length == 0)
                throw new CronFormatException(field, "empty list item.");

            var slash = part.IndexOf('/');
            var range = slash < 0 ? part : part[..slash];
            var step = 1;
            if (slash >= 0)
            {
                var stepText = part[(slash + 1)..];
                if (!int.TryParse(stepText, NumberStyles.None, CultureInfo.InvariantCulture, out step) || step < 1)
                    throw new CronFormatException(field, $"'{stepText}' is not a positive step.");
            }

            int lo, hi;
            if (range is "*" or "?")
            {
                lo = min;
                hi = max;
            }
            else
            {
                var dash = range.IndexOf('-');
                if (dash < 0)
                {
                    lo = hi = ParseValue(range, field, min, max, names);
                }
                else
                {
                    lo = ParseValue(range[..dash], field, min, max, names);
                    hi = ParseValue(range[(dash + 1)..], field, min, max, names);
                    if (lo > hi)
                        throw new CronFormatException(field, $"range {lo}-{hi} is inverted.");
                }
            }

            for (var v = lo; v <= hi; v += step)
                values.Add(v);
        }
        if (values.Count == 0)
            throw new CronFormatException(field, "no values.");
        return values.ToArray();
    }

    private static int ParseValue(string text, string field, int min, int max, string[]? names)
    {
        int value;
        if (names is not null && text.Length == 3 && int.TryParse(text, out _) is false)
        {
            var index = Array.FindIndex(names, n => string.Equals(n, text, StringComparison.OrdinalIgnoreCase));
            if (index < 0)
                throw new CronFormatException(field, $"'{text}' is not a known name.");
            value = names == DayNames ? index : index + 1;
        }
        else if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value))
        {
            throw new CronFormatException(field, $"'{text}' is not a number{(names is null ? "" : " or a name")}.");
        }

        if (value < min || value > max)
            throw new CronFormatException(field, $"{value} is outside {min}-{max}.");
        return value;
    }
}
