namespace NkkinSoft.Charts;

/// <summary>One categorical series. Its values are copied by CategoryData.</summary>
public sealed record CategorySeries(string Name, string Unit, IReadOnlyList<decimal?> Values);

/// <summary>Immutable category-by-series data with a single explicit, case-sensitive unit.</summary>
public sealed class CategoryData
{
    private readonly string[] categories, names;
    private readonly decimal?[] values;

    public CategoryData(IReadOnlyList<string> categories, IReadOnlyList<CategorySeries> series, string unit)
    {
        ArgumentNullException.ThrowIfNull(categories);
        ArgumentNullException.ThrowIfNull(series);
        ArgumentException.ThrowIfNullOrWhiteSpace(unit);
        if (series.Count == 0) throw new ArgumentException("At least one series is required.", nameof(series));
        Unit = unit;
        this.categories = new string[categories.Count];
        names = new string[series.Count];
        values = new decimal?[checked(categories.Count * series.Count)];
        var keys = new HashSet<string>(StringComparer.Ordinal);
        for (int c = 0; c < categories.Count; c++)
        {
            string category = categories[c];
            ArgumentException.ThrowIfNullOrWhiteSpace(category);
            if (!keys.Add(category)) throw new ArgumentException("Duplicate category: " + category, nameof(categories));
            this.categories[c] = category;
        }
        keys.Clear();
        for (int s = 0; s < series.Count; s++)
        {
            CategorySeries item = series[s];
            ArgumentNullException.ThrowIfNull(item);
            ArgumentException.ThrowIfNullOrWhiteSpace(item.Name);
            ArgumentNullException.ThrowIfNull(item.Values);
            if (!keys.Add(item.Name)) throw new ArgumentException("Duplicate series: " + item.Name, nameof(series));
            if (!string.Equals(unit, item.Unit, StringComparison.Ordinal))
                throw new ArgumentException("Mixed units cannot be charted on a single axis.", nameof(series));
            if (item.Values.Count != categories.Count)
                throw new ArgumentException("Each series must contain one value (or null) per category.", nameof(series));
            names[s] = item.Name;
            for (int c = 0; c < categories.Count; c++) values[c * names.Length + s] = item.Values[c];
        }
    }

    public string Unit { get; }
    public int CategoryCount => categories.Length;
    public int SeriesCount => names.Length;
    public string Category(int index) => categories[index];
    public string SeriesName(int index) => names[index];
    public decimal? Value(int category, int series)
    {
        if ((uint)category >= (uint)CategoryCount || (uint)series >= (uint)SeriesCount)
            throw new ArgumentOutOfRangeException(nameof(category));
        return values[category * SeriesCount + series];
    }
}

public enum BarLayout { Grouped, Stacked }
public enum BarOrientation { Vertical, Horizontal }

/// <summary>Exact source coordinates. Null From/To means no geometry should be drawn.</summary>
public readonly record struct BarSegment(int Category, int Series, decimal? Value, decimal? From, decimal? To)
{
    public bool IsDrawn => From.HasValue && To.HasValue;
}

/// <summary>Normalized top-left plot coordinates. Missing/unplottable cells have IsDrawn=false.</summary>
public readonly record struct BarRectangle(int Category, int Series, bool IsDrawn,
    double X, double Y, double Width, double Height);

/// <summary>Immutable exact bar geometry. A stacked category with any unknown value is suppressed in full.</summary>
public sealed class BarGeometry
{
    private readonly BarSegment[] segments;
    private readonly bool[] incomplete;
    private readonly (double Low, double Length)[] normalized;
    public BarGeometry(CategoryData data, BarLayout layout)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (!Enum.IsDefined(layout)) throw new ArgumentOutOfRangeException(nameof(layout));
        Data = data;
        Layout = layout;
        segments = new BarSegment[checked(data.CategoryCount * data.SeriesCount)];
        incomplete = new bool[data.CategoryCount];
        decimal min = 0, max = 0;
        int incompleteCount = 0;
        for (int c = 0; c < data.CategoryCount; c++)
        {
            bool missing = false;
            for (int s = 0; s < data.SeriesCount; s++) if (!data.Value(c, s).HasValue) missing = true;
            incomplete[c] = missing;
            if (missing) incompleteCount++;
            decimal positive = 0, negative = 0;
            for (int s = 0; s < data.SeriesCount; s++)
            {
                decimal? value = data.Value(c, s), from = null, to = null;
                if (value is decimal v && !(layout == BarLayout.Stacked && missing))
                {
                    if (layout == BarLayout.Grouped) { from = 0; to = v; }
                    else if (v >= 0) { from = positive; to = positive = ExactDecimal.Add(positive, v); }
                    else { from = negative; to = negative = ExactDecimal.Add(negative, v); }
                    min = Math.Min(min, Math.Min(from.Value, to.Value));
                    max = Math.Max(max, Math.Max(from.Value, to.Value));
                }
                segments[c * data.SeriesCount + s] = new(c, s, value, from, to);
            }
        }
        Minimum = min; Maximum = max; IncompleteCategoryCount = incompleteCount;
        normalized = new (double Low, double Length)[segments.Length];
        for (int i = 0; i < segments.Length; i++)
        {
            BarSegment segment = segments[i];
            if (!segment.IsDrawn) continue;
            double from = Normalize(segment.From!.Value, min, max), to = Normalize(segment.To!.Value, min, max);
            normalized[i] = (Math.Min(from, to), Math.Abs(to - from));
        }
    }

    public CategoryData Data { get; }
    public BarLayout Layout { get; }
    public int Count => segments.Length;
    public int IncompleteCategoryCount { get; }
    public decimal Minimum { get; }
    public decimal Maximum { get; }
    public double Zero => Normalize(0, Minimum, Maximum);
    public BarSegment this[int index] => segments[index];
    public bool IsIncomplete(int category) => incomplete[category];

    /// <summary>
    /// Fills caller-owned normalized plot coordinates; numeric axis remains conventional.
    /// RTL reverses vertical category order and grouped series order, not numeric values.
    /// Horizontal categories retain top-to-bottom order.
    /// </summary>
    public void FillRectangles(Span<BarRectangle> destination, BarOrientation orientation = BarOrientation.Vertical,
        bool rightToLeft = false, double categoryGap = .22, double seriesGap = .12)
    {
        if (destination.Length < Count) throw new ArgumentException("Destination is too short.", nameof(destination));
        if (!Enum.IsDefined(orientation)) throw new ArgumentOutOfRangeException(nameof(orientation));
        if (!double.IsFinite(categoryGap) || categoryGap is < 0 or >= 1 ||
            !double.IsFinite(seriesGap) || seriesGap is < 0 or >= 1)
            throw new ArgumentOutOfRangeException(nameof(categoryGap));
        if (Count == 0) return;
        double band = 1d / Data.CategoryCount;
        int slots = Layout == BarLayout.Grouped ? Data.SeriesCount : 1;
        double available = band * (1 - categoryGap);
        double slot = available / slots;
        double thickness = slot * (1 - seriesGap);
        bool vertical = orientation == BarOrientation.Vertical;
        for (int i = 0; i < segments.Length; i++)
        {
            BarSegment segment = segments[i];
            if (!segment.IsDrawn) { destination[i] = new(segment.Category, segment.Series, false, 0, 0, 0, 0); continue; }
            int categoryIndex = vertical && rightToLeft ? Data.CategoryCount - 1 - segment.Category : segment.Category;
            int seriesIndex = slots == 1 ? 0 : vertical && rightToLeft ? slots - 1 - segment.Series : segment.Series;
            double position = categoryIndex * band + (band - available) / 2 + seriesIndex * slot + (slot - thickness) / 2;
            (double low, double length) = normalized[i];
            destination[i] = vertical
                ? new(segment.Category, segment.Series, true, position, Math.Clamp(1 - low - length, 0, 1), thickness, length)
                : new(segment.Category, segment.Series, true, low, position, length, thickness);
        }
    }

    public static double Normalize(decimal value, decimal min, decimal max)
    {
        if (min > max || value < min || value > max) throw new ArgumentOutOfRangeException(nameof(value));
        if (min == max) return .5;
        // Decimal range stays far below the finite Double range. Source endpoints remain exact.
        double delta = (double)max - (double)min;
        if (delta <= Math.Max(Math.Abs((double)min), Math.Abs((double)max)) * 1e-9)
            return (double)(ExactDecimal.Scale(value) - ExactDecimal.Scale(min)) /
                   (double)(ExactDecimal.Scale(max) - ExactDecimal.Scale(min));
        return Math.Clamp(((double)value - (double)min) / delta, 0, 1);
    }
}

/// <summary>Exact category quantity plus approximate angular coordinates, expressed in turns.</summary>
public readonly record struct PieSlice(int Category, decimal Value, double StartTurn, double SweepTurn);

/// <summary>Pie/donut geometry only accepts one complete, nonnegative additive series.</summary>
public sealed class PieGeometry
{
    private readonly PieSlice[] slices;
    public PieGeometry(CategoryData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (data.SeriesCount != 1) throw new ArgumentException("Pie geometry requires exactly one series.", nameof(data));
        Data = data;
        bool complete = true;
        System.Numerics.BigInteger total = 0;
        for (int c = 0; c < data.CategoryCount; c++)
        {
            if (data.Value(c, 0) is not decimal value) { complete = false; continue; }
            if (value < 0) throw new ArgumentException("Negative values cannot represent parts of a whole.", nameof(data));
            total += ExactDecimal.Scale(value);
        }
        IsComplete = complete;
        Total = complete ? ExactDecimal.Unscale(total) : null;
        if (Total is null or 0m) { slices = []; return; }
        var result = new List<PieSlice>(data.CategoryCount);
        System.Numerics.BigInteger prefix = 0;
        for (int c = 0; c < data.CategoryCount; c++)
        {
            decimal value = data.Value(c, 0)!.Value;
            if (value == 0) continue;
            System.Numerics.BigInteger amount = ExactDecimal.Scale(value);
            double start = (double)prefix / (double)total;
            double sweep = (double)amount / (double)total;
            result.Add(new(c, value, start, sweep));
            prefix += amount;
        }
        slices = result.ToArray();
    }
    public CategoryData Data { get; }
    public bool IsComplete { get; }
    public decimal? Total { get; }
    public int Count => slices.Length;
    public PieSlice this[int index] => slices[index];
    public void CopySlices(Span<PieSlice> output) => slices.AsSpan().CopyTo(output);
}

public readonly record struct ChartViewport(double MinX, double MaxX, double MinY, double MaxY)
{
    public void Validate()
    {
        if (!double.IsFinite(MinX) || !double.IsFinite(MaxX) || MinX >= MaxX || !double.IsFinite(MaxX - MinX) ||
            !double.IsFinite(MinY) || !double.IsFinite(MaxY) || MinY >= MaxY || !double.IsFinite(MaxY - MinY))
            throw new ArgumentException("Viewport must have positive finite spans.");
    }
}
public readonly record struct PlotPoint(int SourceIndex, double X, double Y);

/// <summary>Unordered immutable scatter observations. Missing Y is NaN. Duplicate coordinates are allowed.</summary>
public sealed class ScatterSeries
{
    private readonly ChartPoint[] points;
    public ScatterSeries(ReadOnlySpan<ChartPoint> samples)
    {
        foreach (ChartPoint p in samples)
            if (!double.IsFinite(p.X) || double.IsInfinity(p.Y))
                throw new ArgumentException("Scatter X must be finite; Y must be finite or NaN.", nameof(samples));
        points = samples.ToArray();
    }
    public int Count => points.Length;
    public ChartPoint this[int index] => points[index];

    /// <summary>Copies exact visible source indices and normalized coordinates; returns count written.
    /// Destination must have capacity for all source points to avoid ambiguous truncation.</summary>
    public int FillVisible(ChartViewport viewport, Span<PlotPoint> destination)
    {
        viewport.Validate();
        if (destination.Length < points.Length) throw new ArgumentException("Destination must hold all source points.", nameof(destination));
        double dx = viewport.MaxX - viewport.MinX, dy = viewport.MaxY - viewport.MinY;
        int count = 0;
        for (int i = 0; i < points.Length; i++)
        {
            ChartPoint p = points[i];
            if (double.IsNaN(p.Y) || p.X < viewport.MinX || p.X > viewport.MaxX || p.Y < viewport.MinY || p.Y > viewport.MaxY)
                continue;
            destination[count++] = new(i, (p.X - viewport.MinX) / dx, 1 - (p.Y - viewport.MinY) / dy);
        }
        return count;
    }
}

public readonly record struct SeriesVertex(int SourceIndex, ChartPoint Point, bool ConnectFromPrevious);

/// <summary>Portable peak-preserving path extraction for line, area and sparkline renderers.</summary>
public static class SeriesGeometry
{
    /// <summary>Writes up to four chronological original vertices per pixel column; preserves source identity.
    /// Mixed missing buckets emit disconnected points; no interpolation or fabricated values.</summary>
    public static int FillPath(AdaptiveSeries series, double minX, double maxX,
        Span<EnvelopeColumn> scratch, Span<SeriesVertex> destination)
    {
        ArgumentNullException.ThrowIfNull(series);
        if (scratch.Length == 0 || destination.Length / 4 < scratch.Length)
            throw new ArgumentException("Provide a nonempty scratch span and at least four vertices per pixel.");
        series.FillEnvelope(minX, maxX, scratch);
        int count = 0;
        bool connect = false;
        Span<int> selected = stackalloc int[4];
        foreach (EnvelopeColumn column in scratch)
        {
            if (column.Count == 0) continue;
            if (column.ValidCount == 0) { connect = false; continue; }
            selected[0] = column.First; selected[1] = column.Minimum;
            selected[2] = column.Maximum; selected[3] = column.Last;
            selected.Sort();
            if (!column.CanConnect) connect = false;
            int last = -1;
            foreach (int index in selected)
            {
                if (index == last) continue;
                destination[count++] = new(index, series[index], connect);
                last = index;
                connect = column.CanConnect;
            }
        }
        return count;
    }
}
