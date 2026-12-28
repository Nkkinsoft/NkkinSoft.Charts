namespace NkkinSoft.Charts;

/// <summary>A finite x coordinate and finite y value, or NaN for a missing y observation.</summary>
public readonly record struct ChartPoint(double X, double Y);

/// <summary>Source indices refer to an immutable AdaptiveSeries; -1 means there is no finite value.</summary>
public readonly record struct EnvelopeColumn(
    int Start, int EndExclusive, int First, int Minimum, int Maximum, int Last, int Missing)
{
    public int Count => EndExclusive - Start;
    public int ValidCount => Count - Missing;
    public bool CanConnect => Count > 0 && Missing == 0;
}

/// <summary>
/// Immutable, strictly x-ordered series with a compact range-extrema index.
/// Viewport queries are allocation-free when the caller supplies the output span.
/// </summary>
public sealed class AdaptiveSeries
{
    private const int BlockSize = 64;
    private readonly ChartPoint[] points;
    private readonly Summary[] tree;
    private readonly int leafBase;

    public AdaptiveSeries(ReadOnlySpan<ChartPoint> samples)
    {
        for (int i = 0; i < samples.Length; i++)
        {
            ChartPoint p = samples[i];
            if (!double.IsFinite(p.X) || double.IsInfinity(p.Y) ||
                (i > 0 && p.X <= samples[i - 1].X))
                throw new ArgumentException("X values must be finite and strictly ascending; Y must be finite or NaN.", nameof(samples));
        }
        points = samples.ToArray();
        int blocks = points.Length / BlockSize + (points.Length % BlockSize == 0 ? 0 : 1);
        leafBase = 1;
        while (leafBase < blocks)
            leafBase = checked(leafBase * 2);
        tree = new Summary[checked(leafBase * 2)];
        Array.Fill(tree, Summary.Empty);
        for (int i = 0; i < blocks; i++)
        {
            int start = i * BlockSize;
            int end = start + Math.Min(BlockSize, points.Length - start);
            tree[leafBase + i] = Scan(start, end);
        }
        for (int i = leafBase - 1; i >= 1; i--)
            tree[i] = Merge(tree[i * 2], tree[i * 2 + 1]);
    }

    public int Count => points.Length;

    public ChartPoint this[int index] => points[index];

    /// <summary>
    /// Fills one exact source envelope per destination pixel column. Columns use
    /// [left,right), except the last includes the right endpoint. No interpolation.
    /// Empty columns are retained, missing values are counted, and extrema use the
    /// earliest index on ties. A renderer must not connect across missing observations.
    /// </summary>
    public void FillEnvelope(double minX, double maxX, Span<EnvelopeColumn> destination)
    {
        ValidateViewport(minX, maxX, destination.Length);
        double width = maxX - minX;
        int start = LowerBound(minX);
        int stop = UpperBound(maxX);
        // Low-density views are faster in one sequential pass than per-column tree lookups.
        // Use a long multiplication to avoid overflow for extreme caller buffer sizes.
        if ((long)(stop - start) <= 256L * destination.Length)
        {
            FillSequential(minX, maxX, width, start, stop, destination);
            return;
        }
        for (int pixel = 0; pixel < destination.Length; pixel++)
        {
            int end = pixel == destination.Length - 1
                ? stop
                : LowerBound(Math.Clamp(minX + width * ((double)(pixel + 1) / destination.Length), minX, maxX));
            Summary s = Query(start, end);
            destination[pixel] = new(start, end, s.First, s.Min, s.Max, s.Last, s.Missing);
            start = end;
        }
    }

    private void FillSequential(double minX, double maxX, double width, int start, int stop,
        Span<EnvelopeColumn> destination)
    {
        int pos = start;
        for (int pixel = 0; pixel < destination.Length; pixel++)
        {
            int begin = pos;
            double right = Math.Clamp(minX + width * ((double)(pixel + 1) / destination.Length), minX, maxX);
            bool lastPixel = pixel == destination.Length - 1;
            int first = -1, min = -1, max = -1, last = -1, missing = 0;
            while (pos < stop && (lastPixel || points[pos].X < right))
            {
                int i = pos++;
                double y = points[i].Y;
                if (double.IsNaN(y)) { missing++; continue; }
                if (first < 0) first = min = max = i;
                else
                {
                    if (y < points[min].Y) min = i;
                    if (y > points[max].Y) max = i;
                }
                last = i;
            }
            destination[pixel] = new(begin, pos, first, min, max, last, missing);
        }
    }

    /// <summary>Exact non-allocating summary of any half-open source-index range.</summary>
    public EnvelopeColumn Summarize(int start, int endExclusive)
    {
        if ((uint)start > (uint)points.Length || endExclusive < start || endExclusive > points.Length)
            throw new ArgumentOutOfRangeException(nameof(start));
        Summary s = Query(start, endExclusive);
        return new(start, endExclusive, s.First, s.Min, s.Max, s.Last, s.Missing);
    }

    private static void ValidateViewport(double minX, double maxX, int columns)
    {
        if (!double.IsFinite(minX) || !double.IsFinite(maxX) || maxX <= minX || !double.IsFinite(maxX - minX))
            throw new ArgumentException("Viewport span must be positive and finite.");
        if (columns <= 0)
            throw new ArgumentException("Provide at least one output column.");
    }

    private int LowerBound(double x)
    {
        int lo = 0, hi = points.Length;
        while (lo < hi)
        {
            int mid = lo + ((hi - lo) >> 1);
            if (points[mid].X < x) lo = mid + 1; else hi = mid;
        }
        return lo;
    }

    private int UpperBound(double x)
    {
        int lo = 0, hi = points.Length;
        while (lo < hi)
        {
            int mid = lo + ((hi - lo) >> 1);
            if (points[mid].X <= x) lo = mid + 1; else hi = mid;
        }
        return lo;
    }

    private Summary Query(int start, int end)
    {
        if (start >= end) return Summary.Empty;
        int firstFull = start / BlockSize + (start % BlockSize == 0 ? 0 : 1);
        int lastFull = end / BlockSize;
        if (firstFull >= lastFull) return Scan(start, end);
        Summary left = Scan(start, firstFull * BlockSize);
        Summary right = Scan(lastFull * BlockSize, end);
        int lo = firstFull + leafBase, hi = lastFull + leafBase;
        while (lo < hi)
        {
            if ((lo & 1) != 0) left = Merge(left, tree[lo++]);
            if ((hi & 1) != 0) right = Merge(tree[--hi], right);
            lo >>= 1;
            hi >>= 1;
        }
        return Merge(left, right);
    }

    private Summary Scan(int start, int end)
    {
        int first = -1, last = -1, min = -1, max = -1, missing = 0;
        for (int i = start; i < end; i++)
        {
            double y = points[i].Y;
            if (double.IsNaN(y)) { missing++; continue; }
            if (first < 0) first = min = max = i;
            else
            {
                if (y < points[min].Y) min = i;
                if (y > points[max].Y) max = i;
            }
            last = i;
        }
        return new(first, min, max, last, missing);
    }

    private Summary Merge(Summary a, Summary b)
    {
        int missing = a.Missing + b.Missing;
        if (a.First < 0) return b with { Missing = missing };
        if (b.First < 0) return a with { Missing = missing };
        int min = points[a.Min].Y <= points[b.Min].Y ? a.Min : b.Min;
        int max = points[a.Max].Y >= points[b.Max].Y ? a.Max : b.Max;
        return new(a.First, min, max, b.Last, missing);
    }

    private readonly record struct Summary(int First, int Min, int Max, int Last, int Missing)
    {
        public static Summary Empty => new(-1, -1, -1, -1, 0);
    }
}
