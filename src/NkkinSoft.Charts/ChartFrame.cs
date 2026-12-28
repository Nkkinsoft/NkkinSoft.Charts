using System.Globalization;

namespace NkkinSoft.Charts;

/// <summary>Chart shapes supported by the portable scene and native preview adapters.</summary>
public enum ChartKind { Line, Area, Sparkline, Bars, Pie, Donut, Scatter }

/// <summary>An immutable chart description. Construct data snapshots before handing them to a UI thread.</summary>
public abstract class ChartModel
{
    private protected ChartModel(string title, string description, ChartKind kind)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(description);
        Title = title; Description = description; Kind = kind;
    }
    public string Title { get; }
    public string Description { get; }
    public ChartKind Kind { get; }
}

public sealed class TrendChartModel : ChartModel
{
    public TrendChartModel(string title, string description, AdaptiveSeries series, double minX, double maxX,
        ChartKind kind = ChartKind.Line, string xUnit = "", string yUnit = "")
        : base(title, description, kind)
    {
        ArgumentNullException.ThrowIfNull(series);
        ArgumentNullException.ThrowIfNull(xUnit); ArgumentNullException.ThrowIfNull(yUnit);
        if (kind is not (ChartKind.Line or ChartKind.Area or ChartKind.Sparkline))
            throw new ArgumentOutOfRangeException(nameof(kind));
        if (!double.IsFinite(minX) || !double.IsFinite(maxX) || maxX <= minX || !double.IsFinite(maxX-minX))
            throw new ArgumentException("X viewport must have a positive finite span.");
        Series = series; MinX = minX; MaxX = maxX; XUnit = xUnit; YUnit = yUnit;
    }
    public AdaptiveSeries Series { get; }
    public double MinX { get; }
    public double MaxX { get; }
    public string XUnit { get; }
    public string YUnit { get; }
}

public sealed class BarChartModel : ChartModel
{
    public BarChartModel(string title, string description, BarGeometry geometry,
        BarOrientation orientation = BarOrientation.Vertical) : base(title, description, ChartKind.Bars)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        if (!Enum.IsDefined(orientation)) throw new ArgumentOutOfRangeException(nameof(orientation));
        Geometry = geometry; Orientation = orientation;
    }
    public BarGeometry Geometry { get; }
    public BarOrientation Orientation { get; }
}

public sealed class PieChartModel : ChartModel
{
    public PieChartModel(string title, string description, PieGeometry geometry, double innerRadius = 0)
        : base(title, description, innerRadius == 0 ? ChartKind.Pie : ChartKind.Donut)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        if (!double.IsFinite(innerRadius) || innerRadius is < 0 or >= .9)
            throw new ArgumentOutOfRangeException(nameof(innerRadius));
        Geometry = geometry; InnerRadius = innerRadius;
    }
    public PieGeometry Geometry { get; }
    public double InnerRadius { get; }
}

public sealed class ScatterChartModel : ChartModel
{
    public ScatterChartModel(string title, string description, ScatterSeries series, ChartViewport viewport,
        string xUnit = "", string yUnit = "") : base(title, description, ChartKind.Scatter)
    {
        ArgumentNullException.ThrowIfNull(series);
        ArgumentNullException.ThrowIfNull(xUnit); ArgumentNullException.ThrowIfNull(yUnit);
        viewport.Validate();
        Series = series; Viewport = viewport; XUnit = xUnit; YUnit = yUnit;
    }
    public ScatterSeries Series { get; }
    public ChartViewport Viewport { get; }
    public string XUnit { get; }
    public string YUnit { get; }
}

/// <summary>Top-left coordinate space supplied by a renderer (pixels, points or any consistent unit).</summary>
public readonly record struct ChartRect(double X, double Y, double Width, double Height)
{
    public double Right => X + Width;
    public double Bottom => Y + Height;
    public bool Contains(double x, double y) => x >= X && x <= Right && y >= Y && y <= Bottom;
    internal void Validate()
    {
        if (!double.IsFinite(X) || !double.IsFinite(Y) || !double.IsFinite(Width) || !double.IsFinite(Height) ||
            !double.IsFinite(Right) || !double.IsFinite(Bottom) || Width <= 0 || Height <= 0)
            throw new ArgumentException("Plot bounds must be finite with positive width and height.");
    }
}

public readonly record struct ChartFramePoint(int SourceIndex, ChartPoint Original,
    double X, double Y, bool ConnectFromPrevious);

public readonly record struct ChartFrameBar(int SourceIndex, BarSegment Evidence, ChartRect Bounds);

/// <summary>Exact source evidence. Index fields not relevant to a chart kind are -1.</summary>
public readonly record struct ChartHit(ChartKind Kind, int SourceIndex, int Category,
    int Series, ChartPoint? Point, decimal? Value);

/// <summary>
/// Immutable geometry projected into one plot area. Rebuild upon model, bounds or RTL change;
/// rendering and hit testing reuse this frame and source indices.
/// </summary>
public sealed class ChartFrame
{
    private readonly ChartFramePoint[] points;
    private readonly ChartFrameBar[] bars;
    private readonly PieSlice[] slices;
    private ChartFrame(ChartModel model, ChartRect plot, bool rtl,
        ChartFramePoint[] points, ChartFrameBar[] bars, PieSlice[] slices,
        ChartRect circle, double minY, double maxY, double zero, int missing, string summary)
    {
        Model = model; Plot = plot; RightToLeft = rtl;
        this.points = points; this.bars = bars; this.slices = slices;
        Circle = circle; MinimumY = minY; MaximumY = maxY; ZeroPosition = zero;
        MissingCount = missing; AccessibilitySummary = summary;
    }
    public ChartModel Model { get; }
    public ChartRect Plot { get; }
    public ChartRect Circle { get; }
    public bool RightToLeft { get; }
    public ReadOnlySpan<ChartFramePoint> Points => points;
    public ReadOnlySpan<ChartFrameBar> Bars => bars;
    public ReadOnlySpan<PieSlice> Slices => slices;
    public double MinimumY { get; }
    public double MaximumY { get; }
    /// <summary>Baseline position in the relevant axis coordinate (vertical Y or horizontal X).</summary>
    public double ZeroPosition { get; }
    public int MissingCount { get; }
    public int EvidenceCount => points.Length + bars.Length + slices.Length;
    public bool HasData => EvidenceCount != 0;
    /// <summary>Semantic evidence traversal in deterministic displayed order, useful for keyboard and accessible selection.</summary>
    public ChartHit EvidenceAt(int index)
    {
        if ((uint)index >= (uint)EvidenceCount) throw new ArgumentOutOfRangeException(nameof(index));
        if (points.Length != 0)
        {
            ChartFramePoint p = points[index];
            return new(Model.Kind, p.SourceIndex, -1, -1, p.Original, null);
        }
        if (bars.Length != 0)
        {
            ChartFrameBar b = bars[index];
            return new(Model.Kind, b.SourceIndex, b.Evidence.Category, b.Evidence.Series, null, b.Evidence.Value);
        }
        PieSlice slice = slices[index];
        return new(Model.Kind, slice.Category, slice.Category, 0, null, slice.Value);
    }
    public string AccessibilitySummary { get; }

    public static ChartFrame Create(ChartModel model, ChartRect plot, bool rightToLeft = false)
    {
        ArgumentNullException.ThrowIfNull(model);
        plot.Validate();
        return model switch
        {
            TrendChartModel trend => BuildTrend(trend, plot, rightToLeft),
            BarChartModel bar => BuildBars(bar, plot, rightToLeft),
            PieChartModel pie => BuildPie(pie, plot, rightToLeft),
            ScatterChartModel scatter => BuildScatter(scatter, plot, rightToLeft),
            _ => throw new ArgumentException("Unsupported chart model.", nameof(model))
        };
    }

    private static ChartFrame BuildTrend(TrendChartModel model, ChartRect plot, bool rtl)
    {
        int columns = (int)Math.Min(4096, Math.Max(1, Math.Ceiling(plot.Width)));
        var envelope = new EnvelopeColumn[columns];
        var source = new SeriesVertex[columns * 4];
        int count = SeriesGeometry.FillPath(model.Series, model.MinX, model.MaxX, envelope, source);
        int missing = 0, visible = 0;
        foreach (EnvelopeColumn column in envelope) { missing += column.Missing; visible += column.ValidCount; }
        double min = model.Kind == ChartKind.Area ? 0 : double.PositiveInfinity;
        double max = model.Kind == ChartKind.Area ? 0 : double.NegativeInfinity;
        for (int i = 0; i < count; i++)
        {
            min = Math.Min(min, source[i].Point.Y);
            max = Math.Max(max, source[i].Point.Y);
        }
        if (count == 0) { min = 0; max = 1; }
        if (min == max)
        {
            double pad = Math.Max(1, Math.Abs(min) * .05);
            min = Math.Max(double.MinValue, min - pad);
            max = Math.Min(double.MaxValue, max + pad);
        }
        var result = new ChartFramePoint[count];
        for (int i = 0; i < count; i++)
        {
            SeriesVertex v = source[i];
            result[i] = new(v.SourceIndex, v.Point,
                plot.X + Unit(v.Point.X, model.MinX, model.MaxX) * plot.Width,
                plot.Y + (1 - Unit(v.Point.Y, min, max)) * plot.Height,
                v.ConnectFromPrevious);
        }
        double zero = plot.Y + (1 - Unit(Math.Clamp(0, min, max), min, max)) * plot.Height;
        string summary = $"{model.Title}. {model.Description} {visible} visible observations; {missing} missing.";
        return new(model, plot, rtl, result, [], [], default, min, max, zero, missing, summary);
    }

    private static ChartFrame BuildBars(BarChartModel model, ChartRect plot, bool rtl)
    {
        BarGeometry geometry = model.Geometry;
        var normalized = new BarRectangle[geometry.Count];
        geometry.FillRectangles(normalized, model.Orientation, rtl);
        int count = 0;
        foreach (BarRectangle r in normalized) if (r.IsDrawn) count++;
        var result = new ChartFrameBar[count];
        int pos = 0;
        for (int i = 0; i < normalized.Length; i++)
        {
            BarRectangle r = normalized[i];
            if (!r.IsDrawn) continue;
            result[pos++] = new(i, geometry[i], new(
                plot.X + r.X * plot.Width, plot.Y + r.Y * plot.Height,
                r.Width * plot.Width, r.Height * plot.Height));
        }
        double zero = model.Orientation == BarOrientation.Vertical
            ? plot.Y + (1 - geometry.Zero) * plot.Height : plot.X + geometry.Zero * plot.Width;
        string summary = $"{model.Title}. {model.Description} {geometry.Data.CategoryCount} categories, " +
            $"{geometry.Data.SeriesCount} series, unit {geometry.Data.Unit}; {geometry.IncompleteCategoryCount} incomplete categories.";
        int missing = 0;
        for (int c = 0; c < geometry.Data.CategoryCount; c++)
            for (int s = 0; s < geometry.Data.SeriesCount; s++)
                if (!geometry.Data.Value(c, s).HasValue) missing++;
        return new(model, plot, rtl, [], result, [], default, (double)geometry.Minimum,
            (double)geometry.Maximum, zero, missing, summary);
    }

    private static ChartFrame BuildPie(PieChartModel model, ChartRect plot, bool rtl)
    {
        double size = Math.Min(plot.Width, plot.Height);
        var circle = new ChartRect(plot.X + (plot.Width - size) / 2, plot.Y + (plot.Height - size) / 2, size, size);
        var result = new PieSlice[model.Geometry.Count];
        model.Geometry.CopySlices(result);
        string summary = $"{model.Title}. {model.Description} " +
            (model.Geometry.Total is decimal value
                ? $"Total {value.ToString(CultureInfo.InvariantCulture)} {model.Geometry.Data.Unit}. {result.Length} positive slices."
                : "Incomplete data; total unknown.");
        int missing = 0;
        for (int c = 0; c < model.Geometry.Data.CategoryCount; c++)
            if (!model.Geometry.Data.Value(c, 0).HasValue) missing++;
        return new(model, plot, rtl, [], [], result, circle, 0, 1, 0, missing, summary);
    }

    private static ChartFrame BuildScatter(ScatterChartModel model, ChartRect plot, bool rtl)
    {
        var temp = new PlotPoint[model.Series.Count];
        int count = model.Series.FillVisible(model.Viewport, temp);
        var result = new ChartFramePoint[count];
        for (int i = 0; i < count; i++)
        {
            PlotPoint point = temp[i];
            result[i] = new(point.SourceIndex, model.Series[point.SourceIndex],
                plot.X + point.X * plot.Width, plot.Y + point.Y * plot.Height, false);
        }
        int missing = 0;
        for (int i = 0; i < model.Series.Count; i++) if (double.IsNaN(model.Series[i].Y)) missing++;
        return new(model, plot, rtl, result, [], [], default, model.Viewport.MinY,
            model.Viewport.MaxY, 0, missing,
            $"{model.Title}. {model.Description} {count} visible points; {missing} missing source observations.");
    }

    /// <summary>
    /// Selects a real displayed observation, rectangle or slice; never interpolates values.
    /// Point tolerance uses the same coordinate units as the plot bounds.
    /// </summary>
    public ChartHit? HitTest(double x, double y, double pointTolerance = 12)
    {
        if (!double.IsFinite(x) || !double.IsFinite(y) || !double.IsFinite(pointTolerance) || pointTolerance < 0)
            throw new ArgumentOutOfRangeException(nameof(pointTolerance));
        if (!Plot.Contains(x, y)) return null;
        if (Model is PieChartModel pie)
        {
            double radius = Circle.Width / 2;
            if (radius <= 0) return null;
            double dx = (x - Circle.X - radius) / radius, dy = (y - Circle.Y - radius) / radius;
            double r2 = dx * dx + dy * dy;
            if (r2 > 1 || r2 < pie.InnerRadius * pie.InnerRadius || (dx == 0 && dy == 0)) return null;
            double turn = (Math.Atan2(dy, dx) + Math.PI / 2) / Math.Tau;
            if (turn < 0) turn += 1; if (turn >= 1) turn -= 1;
            for (int i = 0; i < slices.Length; i++)
            {
                PieSlice slice = slices[i];
                if (turn >= slice.StartTurn && turn < slice.StartTurn + slice.SweepTurn)
                    return new(Model.Kind, slice.Category, slice.Category, 0, null, slice.Value);
            }
            return null;
        }
        if (Model is BarChartModel)
        {
            // Last drawn segment wins a shared boundary. Zero-sized values stay selectable along their marker.
            for (int i = bars.Length - 1; i >= 0; i--)
            {
                ChartFrameBar bar = bars[i];
                ChartRect b = bar.Bounds;
                bool hit = b.Contains(x, y) ||
                    (b.Height == 0 && x >= b.X && x <= b.Right && Math.Abs(y - b.Y) <= pointTolerance) ||
                    (b.Width == 0 && y >= b.Y && y <= b.Bottom && Math.Abs(x - b.X) <= pointTolerance);
                if (hit) return new(Model.Kind, bar.SourceIndex, bar.Evidence.Category,
                    bar.Evidence.Series, null, bar.Evidence.Value);
            }
            return null;
        }

        int best = -1;
        double distance = pointTolerance;
        for (int i = 0; i < points.Length; i++)
        {
            ChartFramePoint p = points[i];
            double dx = Math.Abs(p.X - x), dy = Math.Abs(p.Y - y);
            if (dx > distance || dy > distance) continue;
            double d = double.Hypot(dx, dy);
            if (d < distance || (d == distance && (best < 0 || p.SourceIndex < points[best].SourceIndex)))
            { best = i; distance = d; }
        }
        if (best < 0) return null;
        ChartFramePoint item = points[best];
        return new(Model.Kind, item.SourceIndex, -1, -1, item.Original, null);
    }

    public string DescribeHit(ChartHit hit)
    {
        if (hit.Kind != Model.Kind) throw new ArgumentException("Hit belongs to a different chart kind.", nameof(hit));
        if (Model is BarChartModel b)
        {
            if ((uint)hit.SourceIndex >= (uint)b.Geometry.Count)
                throw new ArgumentException("Unknown bar evidence.", nameof(hit));
            BarSegment segment = b.Geometry[hit.SourceIndex];
            if (!segment.IsDrawn || segment.Category != hit.Category || segment.Series != hit.Series || segment.Value != hit.Value)
                throw new ArgumentException("Bar evidence does not match source.", nameof(hit));
            CategoryData d = b.Geometry.Data;
            return $"{d.Category(segment.Category)} · {d.SeriesName(segment.Series)}: {D(segment.Value)} {d.Unit}";
        }
        if (Model is PieChartModel p)
        {
            foreach (PieSlice slice in slices)
                if (slice.Category == hit.Category && slice.Category == hit.SourceIndex && slice.Value == hit.Value)
                    return $"{p.Geometry.Data.Category(slice.Category)}: {D(slice.Value)} {p.Geometry.Data.Unit}";
            throw new ArgumentException("Pie evidence does not match source.", nameof(hit));
        }
        if (hit.Point is ChartPoint value)
        {
            ChartPoint original = Model switch
            {
                TrendChartModel t when (uint)hit.SourceIndex < (uint)t.Series.Count => t.Series[hit.SourceIndex],
                ScatterChartModel q when (uint)hit.SourceIndex < (uint)q.Series.Count => q.Series[hit.SourceIndex],
                _ => throw new ArgumentException("Unknown point evidence.", nameof(hit))
            };
            if (original != value) throw new ArgumentException("Point evidence does not match source.", nameof(hit));
            (string xu, string yu) = Model switch
            {
                TrendChartModel t => (t.XUnit, t.YUnit),
                ScatterChartModel s => (s.XUnit, s.YUnit),
                _ => ("", "")
            };
            return $"Observation #{hit.SourceIndex}: X {value.X.ToString("G17",CultureInfo.InvariantCulture)} {xu}, Y {value.Y.ToString("G17",CultureInfo.InvariantCulture)} {yu}".Trim();
        }
        throw new ArgumentException("Hit has no source evidence.", nameof(hit));
    }

    private static string D(decimal? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "unknown";
    private static double Unit(double value, double min, double max)
    {
        double span = max - min;
        return span == 0 ? .5 : Math.Clamp(double.IsFinite(span) ? (value - min) / span
            : (value / 2 - min / 2) / (max / 2 - min / 2), 0, 1);
    }
}
