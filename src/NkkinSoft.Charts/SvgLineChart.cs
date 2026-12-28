using System.Globalization;
using System.Text;
using System.Xml.Linq;

namespace NkkinSoft.Charts;

/// <summary>Theme colors are immutable #RRGGBB values. Renderers can provide other adapters.</summary>
public sealed record ChartTheme(string Background, string Foreground, string Grid, string Accent)
{
    public static ChartTheme Light { get; } = new("#FFFFFF", "#192B2B", "#E2EAE7", "#087B68");
    public static ChartTheme Dark { get; } = new("#10201F", "#F0F8F3", "#36514E", "#78DEC4");

    internal void Validate()
    {
        foreach (string value in new[] { Background, Foreground, Grid, Accent })
            if (value is null || value.Length != 7 || value[0] != '#' ||
                !value.AsSpan(1).ToString().All(Uri.IsHexDigit))
                throw new ArgumentException("Theme colors must be #RRGGBB.");
    }
}

/// <summary>Portable SVG export. This is intentionally a one-series static renderer, not an Android view.</summary>
public static class SvgLineChart
{
    private static readonly XNamespace ns = "http://www.w3.org/2000/svg";

    public static string Render(AdaptiveSeries series, double minX, double maxX,
        string title, string description, int width = 800, int height = 380,
        ChartTheme? theme = null, Func<double, string>? xLabel = null, Func<double, string>? yLabel = null)
    {
        ArgumentNullException.ThrowIfNull(series);
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(description);
        if (width is < 220 or > 8192 || height is < 140 or > 8192)
            throw new ArgumentOutOfRangeException(nameof(width), "Supported dimensions are 220–8192 wide, 140–8192 high.");
        theme ??= ChartTheme.Light;
        theme.Validate();
        const int left = 72, top = 55, right = 30, bottom = 48;
        int plotWidth = width - left - right, plotHeight = height - top - bottom;
        var columns = new EnvelopeColumn[plotWidth];
        series.FillEnvelope(minX, maxX, columns);

        double low = double.PositiveInfinity, high = double.NegativeInfinity;
        foreach (EnvelopeColumn column in columns)
        {
            if (column.ValidCount == 0) continue;
            low = Math.Min(low, series[column.Minimum].Y);
            high = Math.Max(high, series[column.Maximum].Y);
        }
        bool hasData = double.IsFinite(low);
        if (!hasData) { low = 0; high = 1; }
        if (low == high)
        {
            // Avoid artificial infinities near Double.MaxValue and unrepresentably small padding.
            double pad = Math.Max(Math.Abs(low) * 0.05, 1);
            low = Math.Max(double.MinValue, low - pad);
            high = Math.Min(double.MaxValue, high + pad);
        }

        double MapX(double x) => left + (x - minX) / (maxX - minX) * plotWidth;
        double MapY(double y) => top + (1 - Fraction(y, low, high)) * plotHeight;
        const string font = "system-ui, sans-serif";
        var root = new XElement(ns + "svg",
            new XAttribute("width", width), new XAttribute("height", height),
            new XAttribute("viewBox", $"0 0 {width} {height}"),
            new XAttribute("role", "img"), new XAttribute("aria-labelledby", "chart-title chart-description"),
            new XElement(ns + "title", new XAttribute("id", "chart-title"), title),
            new XElement(ns + "desc", new XAttribute("id", "chart-description"), description),
            new XElement(ns + "rect", new XAttribute("width", width), new XAttribute("height", height), new XAttribute("fill", theme.Background)),
            Text(left, 28, title, theme.Foreground, font, 18, "start"));
        if (!hasData)
        {
            root.Add(Text(width / 2.0, height / 2.0, "No data", theme.Foreground, font, 14, "middle"));
            return root.ToString(SaveOptions.DisableFormatting);
        }

        for (int tick = 0; tick <= 4; tick++)
        {
            double fraction = tick / 4.0;
            double y = top + (1 - fraction) * plotHeight;
            double value = Interpolate(low, high, fraction);
            root.Add(new XElement(ns + "line", new XAttribute("x1", left), new XAttribute("x2", width - right),
                new XAttribute("y1", F(y)), new XAttribute("y2", F(y)), new XAttribute("stroke", theme.Grid)),
                Text(left - 10, y + 4, yLabel?.Invoke(value) ?? DefaultLabel(value), theme.Foreground, font, 11, "end"));
            double x = left + fraction * plotWidth;
            double xv = Interpolate(minX, maxX, fraction);
            root.Add(Text(x, height - 16, xLabel?.Invoke(xv) ?? DefaultLabel(xv), theme.Foreground, font, 11,
                tick == 0 ? "start" : tick == 4 ? "end" : "middle"));
        }

        var path = new StringBuilder();
        var dots = new StringBuilder();
        bool connected = false;
        Span<int> selected = stackalloc int[4];
        foreach (EnvelopeColumn column in columns)
        {
            if (column.Count == 0) continue; // No observation in this pixel does not imply missing data.
            if (column.ValidCount == 0) { connected = false; continue; }
            selected[0] = column.First; selected[1] = column.Minimum;
            selected[2] = column.Maximum; selected[3] = column.Last;
            selected.Sort();
            int previous = -1;
            bool join = column.CanConnect;
            if (!join) connected = false;
            foreach (int index in selected)
            {
                if (index == previous) continue;
                previous = index;
                ChartPoint p = series[index];
                string x = F(MapX(p.X)), y = F(MapY(p.Y));
                if (!connected) dots.Append("M").Append(x).Append(' ').Append(y).Append("h.01 ");
                path.Append(connected ? 'L' : 'M').Append(x).Append(' ').Append(y).Append(' ');
                connected = join;
            }
        }
        root.Add(new XElement(ns + "path", new XAttribute("d", path.ToString()),
            new XAttribute("fill", "none"), new XAttribute("stroke", theme.Accent),
            new XAttribute("stroke-width", "2.5"), new XAttribute("stroke-linejoin", "round"),
            new XAttribute("stroke-linecap", "round")),
            new XElement(ns + "path", new XAttribute("d", dots.ToString()), new XAttribute("fill", "none"),
                new XAttribute("stroke", theme.Accent), new XAttribute("stroke-width", "4"),
                new XAttribute("stroke-linecap", "round")));
        return root.ToString(SaveOptions.DisableFormatting);
    }

    private static double Fraction(double value, double min, double max)
    {
        double delta = max - min;
        return Math.Clamp(double.IsFinite(delta) ? (value - min) / delta :
            (value / 2 - min / 2) / (max / 2 - min / 2), 0, 1);
    }

    private static double Interpolate(double min, double max, double t) =>
        t == 0 ? min : t == 1 ? max : min * (1 - t) + max * t;

    private static string DefaultLabel(double value) => value.ToString("G4", CultureInfo.InvariantCulture);
    private static string F(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);
    private static XElement Text(double x, double y, string text, string color, string font, int size, string anchor) =>
        new(ns + "text", new XAttribute("x", F(x)), new XAttribute("y", F(y)), new XAttribute("fill", color),
            new XAttribute("font-family", font), new XAttribute("font-size", size),
            new XAttribute("text-anchor", anchor), text);
}
