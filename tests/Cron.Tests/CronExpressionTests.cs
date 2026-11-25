using System;
using System.Linq;
using Xunit;

namespace Cron.Tests;

public class CronExpressionTests
{
    private static readonly DateTimeOffset T0 = new(2026, 6, 1, 10, 7, 30, TimeSpan.Zero); // a Monday

    [Fact]
    public void Step_over_wildcard()
    {
        var next = CronExpression.Parse("*/15 * * * *").GetNext(T0);

        Assert.Equal(new DateTimeOffset(2026, 6, 1, 10, 15, 0, TimeSpan.Zero), next);
    }

    [Fact]
    public void From_is_exclusive()
    {
        var next = CronExpression.Parse("0 12 * * *").GetNext(new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero));

        Assert.Equal(new DateTimeOffset(2026, 6, 2, 12, 0, 0, TimeSpan.Zero), next);
    }

    [Fact]
    public void Daily_at_a_fixed_hour()
    {
        var next = CronExpression.Parse("0 9 * * *").GetNext(T0);

        Assert.Equal(new DateTimeOffset(2026, 6, 2, 9, 0, 0, TimeSpan.Zero), next);
    }

    [Fact]
    public void Minute_list()
    {
        var cron = CronExpression.Parse("5,10 * * * *");

        Assert.Equal(new DateTimeOffset(2026, 6, 1, 10, 10, 0, TimeSpan.Zero), cron.GetNext(T0));
        Assert.Equal(new DateTimeOffset(2026, 6, 1, 11, 5, 0, TimeSpan.Zero), cron.GetNext(new DateTimeOffset(2026, 6, 1, 10, 10, 0, TimeSpan.Zero)));
    }

    [Fact]
    public void Hour_range_with_step()
    {
        var next = CronExpression.Parse("0 9-17/2 * * *").GetNext(T0);

        Assert.Equal(new DateTimeOffset(2026, 6, 1, 11, 0, 0, TimeSpan.Zero), next);
    }

    [Fact]
    public void Day_of_month_and_day_of_week_combine_with_or()
    {
        // 2026-06-05 is a Friday; the 13th comes later. Either matches.
        var next = CronExpression.Parse("0 0 13 * 5").GetNext(new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero));

        Assert.Equal(new DateTimeOffset(2026, 6, 5, 0, 0, 0, TimeSpan.Zero), next);
    }

    [Fact]
    public void Month_names()
    {
        var next = CronExpression.Parse("0 0 1 JAN *").GetNext(T0);

        Assert.Equal(new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero), next);
    }

    [Fact]
    public void Weekday_name_ranges()
    {
        // SUN-THU is the Egyptian workweek; 2026-06-06 is a Saturday.
        var next = CronExpression.Parse("0 9 * * SUN-THU").GetNext(new DateTimeOffset(2026, 6, 6, 12, 0, 0, TimeSpan.Zero));

        Assert.Equal(new DateTimeOffset(2026, 6, 7, 9, 0, 0, TimeSpan.Zero), next);
    }

    [Fact]
    public void Sunday_is_0_and_7()
    {
        var a = CronExpression.Parse("0 0 * * 0").GetNext(T0);
        var b = CronExpression.Parse("0 0 * * 7").GetNext(T0);

        Assert.Equal(a, b);
        Assert.Equal(DayOfWeek.Sunday, a!.Value.DayOfWeek);
    }

    [Fact]
    public void Leap_day_found_years_ahead()
    {
        var next = CronExpression.Parse("0 0 29 2 *").GetNext(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

        Assert.Equal(new DateTimeOffset(2028, 2, 29, 0, 0, 0, TimeSpan.Zero), next);
    }

    [Fact]
    public void Impossible_date_returns_null()
    {
        Assert.Null(CronExpression.Parse("0 0 31 2 *").GetNext(T0));
    }

    [Fact]
    public void Question_mark_is_a_wildcard_in_day_fields()
    {
        var next = CronExpression.Parse("0 12 ? * MON").GetNext(T0);

        // T0 is 10:07 on a Monday, so that same Monday at noon qualifies.
        Assert.Equal(new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero), next);
    }

    [Fact]
    public void Spring_forward_gap_moves_past_the_gap()
    {
        var tz = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
        var next = CronExpression.Parse("30 2 8 3 *").GetNext(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), tz);

        // 2026-03-08 02:30 does not exist in New York; first valid minute is 03:00 EDT.
        Assert.Equal(new DateTimeOffset(2026, 3, 8, 3, 0, 0, TimeSpan.FromHours(-4)), next);
    }

    [Fact]
    public void Fall_back_overlap_picks_the_first_occurrence()
    {
        var tz = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
        var next = CronExpression.Parse("30 1 1 11 *").GetNext(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), tz);

        // 2026-11-01 01:30 happens twice; the EDT (earlier) one wins.
        Assert.Equal(new DateTimeOffset(2026, 11, 1, 1, 30, 0, TimeSpan.FromHours(-4)), next);
    }

    [Fact]
    public void Local_timezone_offsets_are_respected()
    {
        var tz = TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo");
        var next = CronExpression.Parse("0 9 * * *").GetNext(new DateTimeOffset(2026, 6, 1, 10, 0, 0, TimeSpan.Zero), tz);

        Assert.Equal(new DateTimeOffset(2026, 6, 2, 9, 0, 0, TimeSpan.FromHours(3)), next);
    }

    [Fact]
    public void GetNext_enumerates_sequential_occurrences()
    {
        var runs = CronExpression.Parse("0 12 * * MON").GetNext(T0, 3).ToArray();

        Assert.Equal(3, runs.Length);
        Assert.Equal(new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero), runs[0]);
        Assert.Equal(new DateTimeOffset(2026, 6, 8, 12, 0, 0, TimeSpan.Zero), runs[1]);
        Assert.Equal(new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero), runs[2]);
    }

    [Theory]
    [InlineData("* * * *")]           // too few fields
    [InlineData("* * * * * *")]       // too many fields
    [InlineData("61 * * * *")]        // minute out of range
    [InlineData("0 25 * * *")]        // hour out of range
    [InlineData("0 0 * FOO *")]       // unknown month name
    [InlineData("*/0 * * * *")]       // zero step
    [InlineData("5-1 * * * *")]       // inverted range
    [InlineData("0 0 * * 8")]         // weekday out of range
    public void Malformed_expressions_throw(string expression)
    {
        Assert.Throws<CronFormatException>(() => CronExpression.Parse(expression));
    }

    [Fact]
    public void TryParse_never_throws()
    {
        Assert.True(CronExpression.TryParse("0 9 * * SUN-THU", out var good));
        Assert.NotNull(good);
        Assert.False(CronExpression.TryParse("not a cron", out var bad));
        Assert.Null(bad);
    }
}
