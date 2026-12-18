using System;
using System.Collections.Generic;

namespace AC.Logic
{
    /// <summary>Something AC.Auto could buy (spec 003). Cost in the planet's cash, converted from BigDouble.</summary>
    public readonly struct Candidate
    {
        public Candidate(string id, double cost, string currency, double amount)
        {
            Id = id;
            Cost = cost;
            Currency = currency;
            Amount = amount;
        }

        public string Id { get; }
        public double Cost { get; }

        /// <summary>The currency the cost is paid in. Only the planet's cash is ever spent.</summary>
        public string Currency { get; }

        /// <summary>Units bought (businesses) or 1. A stale milestone can give 0 or less: never bought.</summary>
        public double Amount { get; }
    }

    /// <summary>Decision rules for AC.Auto (spec 003).</summary>
    public static class AutoRules
    {
        /// <summary>Event planets are paused unless "Run on events" is on (Eren, 2026-12-18).</summary>
        public static bool AllowedHere(bool isEvent, bool runOnEvents) => !isEvent || runOnEvents;

        /// <summary>The most one purchase may cost: <paramref name="percent"/> of cash, percent clamped to 1..100.</summary>
        public static double SpendLimit(double cash, double percent)
        {
            double p = double.IsNaN(percent) ? 100 : Math.Max(1, Math.Min(100, percent));
            return double.IsNaN(cash) ? 0 : Math.Max(0, cash) * p / 100;
        }

        /// <summary>
        /// The cheapest valid candidate, affordable or not (for "next planned"); first one on a tie. Valid: paid in
        /// <paramref name="cashId"/>, amount above 0, cost 0 or more, and not in <paramref name="skip"/> (recent
        /// failures).
        /// </summary>
        public static Candidate? Cheapest(string cashId, ICollection<string> skip, IReadOnlyList<Candidate> candidates)
        {
            Candidate? best = null;
            foreach (Candidate c in candidates)
            {
                if (!(c.Cost >= 0) || !(c.Amount > 0) || c.Currency != cashId || skip.Contains(c.Id))
                    continue;
                if (best == null || c.Cost < best.Value.Cost)
                    best = c;
            }
            return best;
        }

        /// <summary>The cheapest candidate that costs at most the spend limit, or none.</summary>
        public static Candidate? PickCheapest(string cashId, ICollection<string> skip, IReadOnlyList<Candidate> candidates, double cash, double spendPercent)
        {
            Candidate? best = Cheapest(cashId, skip, candidates);
            return best != null && best.Value.Cost <= SpendLimit(cash, spendPercent) ? best : null;
        }
    }

    /// <summary>The last N actions, newest first.</summary>
    public sealed class ActionLog
    {
        private readonly int capacity;
        private readonly List<string> entries = new List<string>();

        public ActionLog(int capacity)
        {
            this.capacity = Math.Max(1, capacity);
        }

        public IReadOnlyList<string> Entries => entries;

        /// <summary>Entries ever added, including the ones dropped past the capacity (the spec 005 probe logs it).</summary>
        public int Total { get; private set; }

        public void Add(string entry)
        {
            Total++;
            entries.Insert(0, entry);
            if (entries.Count > capacity)
                entries.RemoveAt(entries.Count - 1);
        }
    }

    /// <summary>Ids whose purchase failed are skipped for a while, so one failing item cannot block the rest.</summary>
    public sealed class FailureCooldown
    {
        private readonly double seconds;
        private readonly Dictionary<string, double> until = new Dictionary<string, double>();

        public FailureCooldown(double seconds)
        {
            this.seconds = seconds;
        }

        public void Fail(string id, double now) => until[id] = now + seconds;

        public HashSet<string> Blocked(double now)
        {
            var blocked = new HashSet<string>();
            foreach (var pair in until)
                if (now < pair.Value)
                    blocked.Add(pair.Key);
            return blocked;
        }
    }

    /// <summary>Trips after N failures in a row; a success resets it. A one-tick glitch is not a broken hook.</summary>
    public sealed class ErrorStreak
    {
        private readonly int limit;
        private int count;

        public ErrorStreak(int limit)
        {
            this.limit = Math.Max(1, limit);
        }

        /// <summary>Records one tick; true when the streak reaches the limit.</summary>
        public bool Record(bool ok)
        {
            count = ok ? 0 : count + 1;
            return count >= limit;
        }
    }
}
