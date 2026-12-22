using System;
using System.Globalization;

namespace AutoEcole.Application
{
    /// <summary>Where the trial's two dates are kept: the school settings of the database.</summary>
    public interface ITrialStore
    {
        string? Get(string key);

        void Set(string key, string value);
    }

    /// <summary>Where a trial stands at a given moment.</summary>
    public sealed class TrialStatus
    {
        /// <summary>The trial is running: everything works, with a reminder of the days left.</summary>
        public bool IsActive { get; set; }

        /// <summary>The trial is over, or its record was tampered with: only the licence screen opens.</summary>
        public bool IsExpired => !IsActive;

        /// <summary>Whole days left, counting the one under way: 7 on the first day, 1 on the last.</summary>
        public int DaysLeft { get; set; }

        /// <summary>When the trial ends (UTC).</summary>
        public DateTime EndsAtUtc { get; set; }
    }

    /// <summary>
    /// The free trial: a school that has not imported a licence can use the whole application for <see cref="Days"/> days
    /// from its first use, then only the licence screen opens. The start is written to the database the first time it is
    /// asked for, together with the latest moment the clock was seen at, so that setting the computer's date back does not
    /// give the days again. A start that is unreadable or in the future counts as an ended trial.
    /// </summary>
    public sealed class TrialService
    {
        public const int Days = 7;
        public const string StartedKey = "trial.started_at";
        public const string LastSeenKey = "trial.last_seen_at";

        private const string Format = "yyyy-MM-ddTHH:mm:ssZ";

        /// <summary>The last-seen date is rewritten at most this often, so a check every minute does not write every time.</summary>
        private static readonly TimeSpan SeenGrain = TimeSpan.FromMinutes(10);

        private readonly ITrialStore _store;
        private readonly int _days;

        public TrialService(ITrialStore store, int days = Days)
        {
            _store = store;
            _days = days;
        }

        /// <summary>Where the trial stands now; starts it on the first call, and moves the last-seen date forward.</summary>
        public TrialStatus Check(DateTime nowUtc)
        {
            var startedText = _store.Get(StartedKey);
            if (string.IsNullOrWhiteSpace(startedText))
            {
                _store.Set(StartedKey, Write(nowUtc));
                _store.Set(LastSeenKey, Write(nowUtc));
                return Evaluate(nowUtc, nowUtc, nowUtc, _days);
            }

            var started = Read(startedText);
            if (started == null)
            {
                return Ended(nowUtc);
            }

            // The clock only counts forward: a date set back leaves the trial where it was.
            var lastSeen = Read(_store.Get(LastSeenKey));
            var effective = lastSeen.HasValue && lastSeen.Value > nowUtc ? lastSeen.Value : nowUtc;
            if (!lastSeen.HasValue || effective - lastSeen.Value >= SeenGrain)
            {
                _store.Set(LastSeenKey, Write(effective));
            }

            return Evaluate(started.Value, effective, nowUtc, _days);
        }

        /// <summary>The status of a trial begun at <paramref name="started"/>, the clock being at <paramref name="effective"/>.</summary>
        public static TrialStatus Evaluate(DateTime started, DateTime effective, DateTime nowUtc, int days = Days)
        {
            // A start well ahead of the clock cannot be real: it would give the trial more than its days.
            if (started > effective.AddDays(1))
            {
                return Ended(nowUtc);
            }

            var ends = started.AddDays(days);
            var left = ends - (effective > started ? effective : started);
            if (left <= TimeSpan.Zero)
            {
                return new TrialStatus { IsActive = false, DaysLeft = 0, EndsAtUtc = ends };
            }

            return new TrialStatus { IsActive = true, DaysLeft = (int)Math.Ceiling(left.TotalDays), EndsAtUtc = ends };
        }

        private static TrialStatus Ended(DateTime nowUtc)
        {
            return new TrialStatus { IsActive = false, DaysLeft = 0, EndsAtUtc = nowUtc };
        }

        private static string Write(DateTime utc)
        {
            return utc.ToUniversalTime().ToString(Format, CultureInfo.InvariantCulture);
        }

        private static DateTime? Read(string? text)
        {
            return DateTime.TryParseExact(text ?? "", Format, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var value)
                ? value
                : (DateTime?)null;
        }
    }
}
