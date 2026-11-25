using System;

namespace Cron;

/// <summary>A cron expression that could not be parsed.</summary>
public sealed class CronFormatException : FormatException
{
    /// <summary>Creates the exception with the failing field and reason.</summary>
    public CronFormatException(string field, string reason)
        : base($"Invalid cron field '{field}': {reason}")
    {
        Field = field;
    }

    /// <summary>The field text that failed to parse.</summary>
    public string Field { get; }
}
