using System.Collections.ObjectModel;
using System.Numerics;

namespace NkkinSoft.Charts;

/// <summary>Data window with inclusive start and exclusive end, compared as instants.</summary>
public readonly record struct TimeWindow(DateTimeOffset Start, DateTimeOffset End)
{
    public bool Contains(DateTimeOffset instant) => instant >= Start && instant < End;
    public bool IsValid => Start < End;
}

/// <summary>One immutable observation. Null Value means missing, not zero.</summary>
public sealed record Observation(string Id, string Group, DateTimeOffset Time, string Unit, decimal? Value);

/// <summary>Known subtotal is always explicit; Total is null when evidence is incomplete.</summary>
public readonly record struct PeriodTotal(decimal KnownSubtotal, int KnownCount, int MissingCount, bool IsComplete)
{
    public int Count => checked(KnownCount + MissingCount);
    public decimal? Total => IsComplete ? KnownSubtotal : null;
}

public sealed class Contribution
{
    internal Contribution(string group, PeriodTotal previous, PeriodTotal current,
        ReadOnlyCollection<Observation> previousEvidence, ReadOnlyCollection<Observation> currentEvidence)
    {
        Group = group;
        Previous = previous;
        Current = current;
        PreviousEvidence = previousEvidence;
        CurrentEvidence = currentEvidence;
        Delta = Previous.Total is decimal p && Current.Total is decimal c ? ExactDecimal.Subtract(c, p) : null;
    }

    public string Group { get; }
    public PeriodTotal Previous { get; }
    public PeriodTotal Current { get; }
    public ReadOnlyCollection<Observation> PreviousEvidence { get; }
    public ReadOnlyCollection<Observation> CurrentEvidence { get; }
    public decimal? Delta { get; }
}

public sealed class InsightReport
{
    internal InsightReport(string unit, TimeWindow previousWindow, TimeWindow currentWindow,
        PeriodTotal previous, PeriodTotal current, Contribution[] groups)
    {
        Unit = unit;
        PreviousWindow = previousWindow;
        CurrentWindow = currentWindow;
        Previous = previous;
        Current = current;
        Groups = Array.AsReadOnly(groups);
        Delta = Previous.Total is decimal p && Current.Total is decimal c ? ExactDecimal.Subtract(c, p) : null;
    }
    public string Unit { get; }
    public TimeWindow PreviousWindow { get; }
    public TimeWindow CurrentWindow { get; }
    public PeriodTotal Previous { get; }
    public PeriodTotal Current { get; }

    /// <summary>Exact known contributions first, sorted by absolute delta then ordinal group key.</summary>
    public ReadOnlyCollection<Contribution> Groups { get; }

    public decimal? Delta { get; }

    /// <summary>Conservative relative change, defined only for a positive complete baseline.</summary>
    public decimal? RelativeChange => Previous.Total is decimal p && p > 0m && Delta is decimal d ? DivideOrUnknown(d, p) : null;

    private static decimal? DivideOrUnknown(decimal numerator, decimal denominator)
    {
        try { return numerator / denominator; }
        catch (OverflowException) { return null; }
    }

    /// <summary>Projects the current total without mutating the input observations or report.</summary>
    public ScenarioResult Simulate(string group, decimal adjustment, string unit)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(group);
        if (!string.Equals(Unit, unit, StringComparison.Ordinal))
            throw new ArgumentException("Scenario unit must match report unit.", nameof(unit));
        Contribution? match = null;
        foreach (Contribution item in Groups)
            if (string.Equals(item.Group, group, StringComparison.Ordinal)) { match = item; break; }
        if (match is null) throw new ArgumentException("Unknown group.", nameof(group));
        decimal? projectedGroup = match.Current.Total is decimal g ? ExactDecimal.Add(g, adjustment) : null;
        decimal? projectedTotal = Current.Total is decimal t ? ExactDecimal.Add(t, adjustment) : null;
        return new(group, unit, adjustment, match.Current.Total, projectedGroup, Current.Total, projectedTotal);
    }
}

public readonly record struct ScenarioResult(
    string Group, string Unit, decimal Adjustment, decimal? OriginalGroup,
    decimal? ProjectedGroup, decimal? OriginalTotal, decimal? ProjectedTotal);

/// <summary>Deterministic, offline additive attribution. This is not causal inference or a forecast.</summary>
public static class ChartIntelligence
{
    /// <param name="observations">Observation IDs must be unique in the supplied sequence.</param>
    /// <param name="previous">Earlier half-open time window.</param>
    /// <param name="current">Later non-overlapping half-open time window.</param>
    /// <param name="unit">Explicit, case-sensitive unit. Mixed-unit observations in either window are rejected.</param>
    /// <param name="completeEventLog">True only when the caller knows the input covers both windows.
    /// Otherwise an absent group or period has unknown total, and even nonempty partial periods are marked incomplete.
    /// Missing values always make the affected period incomplete.</param>
    public static InsightReport Compare(IEnumerable<Observation> observations, TimeWindow previous, TimeWindow current,
        string unit, bool completeEventLog = false)
    {
        ArgumentNullException.ThrowIfNull(observations);
        ArgumentException.ThrowIfNullOrWhiteSpace(unit);
        if (!previous.IsValid || !current.IsValid || previous.End > current.Start)
            throw new ArgumentException("Provide ordered, valid, non-overlapping time windows.");

        var ids = new HashSet<string>(StringComparer.Ordinal);
        var groups = new Dictionary<string, GroupAccumulator>(StringComparer.Ordinal);
        var p = new Accumulator();
        var c = new Accumulator();

        foreach (Observation item in observations)
        {
            ArgumentNullException.ThrowIfNull(item);
            ArgumentException.ThrowIfNullOrWhiteSpace(item.Id);
            ArgumentException.ThrowIfNullOrWhiteSpace(item.Group);
            ArgumentException.ThrowIfNullOrWhiteSpace(item.Unit);
            if (!ids.Add(item.Id))
                throw new ArgumentException("Duplicate observation ID: " + item.Id, nameof(observations));
            bool inPrevious = previous.Contains(item.Time);
            if (!inPrevious && !current.Contains(item.Time)) continue;
            if (!string.Equals(unit, item.Unit, StringComparison.Ordinal))
                throw new ArgumentException("Mixed units cannot be added: " + item.Unit, nameof(observations));
            if (!groups.TryGetValue(item.Group, out GroupAccumulator? group))
                groups.Add(item.Group, group = new GroupAccumulator());
            if (inPrevious) { group.Previous.Add(item); p.Add(item, keepEvidence: false); }
            else { group.Current.Add(item); c.Add(item, keepEvidence: false); }
        }

        var result = new Contribution[groups.Count];
        int i = 0;
        foreach ((string key, GroupAccumulator group) in groups)
        {
            result[i++] = new(key, group.Previous.Finish(completeEventLog), group.Current.Finish(completeEventLog),
                group.Previous.Evidence(), group.Current.Evidence());
        }

        Array.Sort(result, static (a, b) =>
        {
            decimal? da = a.Delta, db = b.Delta;
            if (da.HasValue != db.HasValue) return da.HasValue ? -1 : 1;
            if (da is decimal av && db is decimal bv)
            {
                int order = decimal.Abs(bv).CompareTo(decimal.Abs(av));
                if (order != 0) return order;
            }
            return StringComparer.Ordinal.Compare(a.Group, b.Group);
        });
        // Reject unrepresentable aggregate deltas before returning a report.
        PeriodTotal pt = p.Finish(completeEventLog), ct = c.Finish(completeEventLog);
        return new(unit, previous, current, pt, ct, result);
    }

    private sealed class GroupAccumulator
    {
        public Accumulator Previous { get; } = new();
        public Accumulator Current { get; } = new();
    }

    private sealed class Accumulator
    {
        private readonly List<Observation> evidence = new();
        private BigInteger known;
        private int knownCount, missingCount;

        public void Add(Observation item, bool keepEvidence = true)
        {
            if (item.Value is decimal value) { known += ExactDecimal.Scale(value); knownCount = checked(knownCount + 1); }
            else missingCount = checked(missingCount + 1);
            if (keepEvidence) evidence.Add(item);
        }

        public PeriodTotal Finish(bool complete) => new(ExactDecimal.Unscale(known), knownCount, missingCount, complete && missingCount == 0);

        public ReadOnlyCollection<Observation> Evidence()
        {
            evidence.Sort(static (a, b) =>
            {
                int t = a.Time.CompareTo(b.Time);
                return t != 0 ? t : StringComparer.Ordinal.Compare(a.Id, b.Id);
            });
            return Array.AsReadOnly(evidence.ToArray());
        }
    }
}

/// <summary>Accumulate exact decimal coefficients at scale 28, never silently round an additive total.</summary>
internal static class ExactDecimal
{
    private static readonly BigInteger[] powers = Enumerable.Range(0, 29).Select(i => BigInteger.Pow(10, i)).ToArray();
    private static readonly BigInteger max96 = (BigInteger.One << 96) - 1;

    public static BigInteger Scale(decimal value)
    {
        Span<int> bits = stackalloc int[4];
        decimal.GetBits(value, bits);
        BigInteger coefficient = ((BigInteger)(uint)bits[2] << 64) |
                                 ((BigInteger)(uint)bits[1] << 32) | (uint)bits[0];
        int scale = (bits[3] >> 16) & 0xFF;
        BigInteger scaled = coefficient * powers[28 - scale];
        return bits[3] < 0 ? -scaled : scaled;
    }

    public static decimal Unscale(BigInteger scaled)
    {
        if (scaled.IsZero) return 0m;
        bool negative = scaled.Sign < 0;
        BigInteger value = BigInteger.Abs(scaled);
        byte scale = 28;
        while (scale > 0)
        {
            BigInteger quotient = BigInteger.DivRem(value, 10, out BigInteger residue);
            if (!residue.IsZero) break;
            value = quotient;
            scale--;
        }
        if (value > max96) throw new OverflowException("Exact additive result cannot be represented as a Decimal.");
        int low = unchecked((int)(uint)(value & uint.MaxValue));
        int mid = unchecked((int)(uint)((value >> 32) & uint.MaxValue));
        int high = unchecked((int)(uint)((value >> 64) & uint.MaxValue));
        return new decimal(low, mid, high, negative, scale);
    }

    public static decimal Add(decimal a, decimal b) => Unscale(Scale(a) + Scale(b));
    public static decimal Subtract(decimal a, decimal b) => Unscale(Scale(a) - Scale(b));
}
