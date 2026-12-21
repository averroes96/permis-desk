using AutoEcole.Application;
using Xunit;

namespace AutoEcole.Application.Tests;

public class TrialTests
{
    private static readonly DateTime Start = new DateTime(2026, 12, 21, 9, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void The_trial_starts_on_the_first_check_and_counts_seven_days_down_to_the_last()
    {
        var store = new MemoryStore();
        var trial = new TrialService(store);

        var first = trial.Check(Start);
        Assert.True(first.IsActive);
        Assert.Equal(7, first.DaysLeft);
        Assert.Equal(Start.AddDays(7), first.EndsAtUtc);
        Assert.Equal("2026-12-21T09:00:00Z", store.Values[TrialService.StartedKey]);

        // A later check finds the same start; it does not begin the trial again.
        Assert.Equal(7, new TrialService(store).Check(Start.AddHours(23)).DaysLeft);
        Assert.Equal(6, trial.Check(Start.AddDays(1).AddMinutes(1)).DaysLeft);
        Assert.Equal(2, trial.Check(Start.AddDays(5).AddHours(2)).DaysLeft);
        var lastDay = trial.Check(Start.AddDays(6).AddHours(23));
        Assert.True(lastDay.IsActive);
        Assert.Equal(1, lastDay.DaysLeft);
    }

    [Fact]
    public void The_trial_ends_after_seven_days_and_stays_ended()
    {
        var store = new MemoryStore();
        var trial = new TrialService(store);
        trial.Check(Start);

        var ended = trial.Check(Start.AddDays(7));
        Assert.True(ended.IsExpired);
        Assert.False(ended.IsActive);
        Assert.Equal(0, ended.DaysLeft);
        Assert.True(trial.Check(Start.AddDays(40)).IsExpired);
        Assert.True(new TrialService(store).Check(Start.AddDays(8)).IsExpired);
    }

    [Fact]
    public void Setting_the_clock_back_does_not_give_the_days_again()
    {
        var store = new MemoryStore();
        var trial = new TrialService(store);
        trial.Check(Start);

        // The clock is seen at day 8, then put back to day 2.
        Assert.True(trial.Check(Start.AddDays(8)).IsExpired);
        Assert.True(trial.Check(Start.AddDays(2)).IsExpired);
        Assert.True(new TrialService(store).Check(Start.AddDays(1)).IsExpired);

        // Putting it back before the start changes nothing either.
        var other = new MemoryStore();
        var service = new TrialService(other);
        service.Check(Start);
        service.Check(Start.AddDays(3));
        Assert.Equal(4, service.Check(Start.AddDays(-30)).DaysLeft);
    }

    [Fact]
    public void An_unreadable_or_future_start_is_an_ended_trial()
    {
        var garbage = new MemoryStore();
        garbage.Values[TrialService.StartedKey] = "demain";
        Assert.True(new TrialService(garbage).Check(Start).IsExpired);

        var future = new MemoryStore();
        future.Values[TrialService.StartedKey] = "2030-01-01T00:00:00Z";
        Assert.True(new TrialService(future).Check(Start).IsExpired);

        // A missing last-seen date is not a reason to refuse: the start is used.
        var noLastSeen = new MemoryStore();
        noLastSeen.Values[TrialService.StartedKey] = "2026-12-20T09:00:00Z";
        Assert.Equal(6, new TrialService(noLastSeen).Check(Start).DaysLeft);
    }

    [Fact]
    public void The_last_seen_date_is_not_written_at_every_check()
    {
        var store = new MemoryStore();
        var trial = new TrialService(store);
        trial.Check(Start);
        var writes = store.Writes;

        trial.Check(Start.AddMinutes(1));
        trial.Check(Start.AddMinutes(5));
        Assert.Equal(writes, store.Writes);

        trial.Check(Start.AddMinutes(11));
        Assert.Equal(writes + 1, store.Writes);
        Assert.Equal("2026-12-21T09:11:00Z", store.Values[TrialService.LastSeenKey]);
    }

    [Fact]
    public void A_trial_can_be_made_shorter_for_a_test_build()
    {
        var trial = new TrialService(new MemoryStore(), 0);
        Assert.True(trial.Check(Start).IsExpired);
        Assert.Equal(3, new TrialService(new MemoryStore(), 3).Check(Start).DaysLeft);
    }

    private sealed class MemoryStore : ITrialStore
    {
        public Dictionary<string, string> Values { get; } = new Dictionary<string, string>();

        public int Writes { get; private set; }

        public string? Get(string key)
        {
            return Values.TryGetValue(key, out var value) ? value : null;
        }

        public void Set(string key, string value)
        {
            Values[key] = value;
            Writes++;
        }
    }
}
