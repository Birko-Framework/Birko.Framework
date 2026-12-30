using System;

namespace Birko.Data.Stores
{
    /// <summary>
    /// Shared parser for human-readable time interval strings (e.g., "5 minutes", "1 hour", "00:15:00").
    /// Used by aggregation helpers across SQL, ElasticSearch, and LINQ fallback implementations.
    /// </summary>
    public static class TimeIntervalParser
    {
        /// <summary>
        /// Parses a time interval string into a <see cref="TimeSpan"/>.
        /// Supports TimeSpan format ("00:05:00", "1.00:00:00") and human-readable ("5 minutes", "1 hour", "30 s").
        /// Returns <see cref="TimeSpan.Zero"/> if the interval cannot be parsed.
        /// </summary>
        public static TimeSpan Parse(string interval)
        {
            if (string.IsNullOrWhiteSpace(interval))
            {
                return TimeSpan.Zero;
            }

            // TASK-152 (SH-M386): invariant culture. "1.5 hours" failed under a comma-decimal culture (sk-SK, de-DE) and
            // came back as TimeSpan.Zero, so the same query bucketed differently by process locale.
            var invariant = System.Globalization.CultureInfo.InvariantCulture;
            if (TimeSpan.TryParse(interval, invariant, out var ts))
            {
                return ts;
            }

            var parts = interval.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 2 && double.TryParse(parts[0], System.Globalization.NumberStyles.Float, invariant, out var value))
            {
                return parts[1].ToLowerInvariant() switch
                {
                    "second" or "seconds" or "s" => TimeSpan.FromSeconds(value),
                    "minute" or "minutes" or "m" or "min" or "mins" => TimeSpan.FromMinutes(value),
                    "hour" or "hours" or "h" or "hr" or "hrs" => TimeSpan.FromHours(value),
                    "day" or "days" or "d" => TimeSpan.FromDays(value),
                    _ => TimeSpan.Zero
                };
            }

            return TimeSpan.Zero;
        }

        /// <summary>
        /// TASK-913: the refusal of a time bucket interval <see cref="Parse"/> could not read as a positive interval, naming
        /// both forms it reads. The one producer for every aggregation that buckets by time; it said only "is not a positive
        /// interval", which reads as a value error for a syntax one (<c>"1h"</c>).
        /// </summary>
        public static ArgumentException Refusal(string? interval, string paramName)
            => new($"Time bucket interval '{interval}' could not be read as a positive interval. Write a TimeSpan "
                   + "(\"01:00:00\") or a number, a space and a unit (\"1 hour\", \"30 s\", \"1.5 hours\").", paramName);

        /// <summary>
        /// Formats a time interval string into SQL-friendly format (e.g., "5 minutes", "1 hours").
        /// Handles both TimeSpan and human-readable input formats.
        /// </summary>
        public static string ToSqlInterval(string interval)
        {
            var ts = Parse(interval);
            if (ts > TimeSpan.Zero)
            {
                if (ts.TotalDays >= 1) return $"{(int)ts.TotalDays} days";
                if (ts.TotalHours >= 1) return $"{(int)ts.TotalHours} hours";
                if (ts.TotalMinutes >= 1) return $"{(int)ts.TotalMinutes} minutes";
                return $"{(int)ts.TotalSeconds} seconds";
            }

            // TASK-180, SH-L351: refused. The text was returned as it came, for a caller to put into SQL, so text this parser
            // could not read reached the statement unchecked (rule 34: the API's answer is a value it produced, never the input).
            throw Refusal(interval, nameof(interval));
        }
    }
}
