using Cron;

var cairo = TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo");
var now = DateTimeOffset.UtcNow;

(string Expression, string Why)[] schedules =
{
    ("*/15 * * * *", "health check, every quarter hour"),
    ("0 9 * * SUN-THU", "standup reminder, 9 AM on the Egyptian workweek"),
    ("30 17 * * 5", "weekend kickoff, Friday 5:30 PM"),
    ("0 0 1 * *", "monthly invoice run"),
    ("0 0 29 2 *", "leap-day-only job"),
};

Console.WriteLine($"now: {now:yyyy-MM-dd HH:mm zzz}  (occurrences shown in Africa/Cairo)");
Console.WriteLine();

foreach (var (expression, why) in schedules)
{
    var cron = CronExpression.Parse(expression);
    Console.WriteLine($"{expression,-18} {why}");
    foreach (var run in cron.GetNext(now, 5, cairo))
        Console.WriteLine($"  {TimeZoneInfo.ConvertTime(run, cairo):ddd yyyy-MM-dd HH:mm zzz}");
    Console.WriteLine();
}
