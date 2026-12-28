using System.Globalization;
using System.Text;
using System.Xml.Linq;

namespace NkkinSoft.Charts;

/// <summary>Static portable SVG exporters. Native touch, keyboard, and screen-reader semantics belong in future adapters.</summary>
public static class SvgCharts
{
    private static readonly XNamespace ns = "http://www.w3.org/2000/svg";
    private static readonly string[] lightPalette = ["#087B68", "#AD6423", "#3566B5", "#8C4DA3", "#BD4358", "#56783D", "#337C92", "#886652"];
    private static readonly string[] darkPalette = ["#78DEC4", "#FFC47D", "#9CBFFF", "#E0AEF5", "#F8A8B4", "#BDD88E", "#8DDBED", "#E2BB99"];

    public static string RenderBars(BarGeometry geometry, string title, string description,
        BarOrientation orientation = BarOrientation.Vertical, int width = 800, int height = 420,
        ChartTheme? theme = null, bool rightToLeft = false, IReadOnlyList<string>? palette = null,
        Func<decimal, string>? valueLabel = null, string missingLabel = "Missing values")
    {
        ArgumentNullException.ThrowIfNull(geometry);
        ArgumentNullException.ThrowIfNull(missingLabel);
        CategoryData data = geometry.Data;
        if (data.CategoryCount > 100 || data.SeriesCount > 12)
            throw new ArgumentException("Readability limit: at most 100 categories and 12 series per static chart.");
        theme ??= ChartTheme.Light;
        string[] colors = Palette(theme, palette);
        var svg = Canvas(width, height, title, $"{description} Unit: {data.Unit}. Incomplete categories: {geometry.IncompleteCategoryCount}.", theme, rightToLeft);
        if (data.CategoryCount == 0) return Empty(svg, width, height, "No data", theme);
        bool vertical = orientation == BarOrientation.Vertical;
        if (!Enum.IsDefined(orientation)) throw new ArgumentOutOfRangeException(nameof(orientation));
        int top = 72, left = vertical ? 70 : 130, right = 24, bottom = 52;
        int pw = width - left - right, ph = height - top - bottom;
        if (pw < 60 || ph < 40) throw new ArgumentException("Canvas is too small for bars and labels.");
        var rects = new BarRectangle[geometry.Count];
        geometry.FillRectangles(rects, orientation, rightToLeft);
        bool any = false;
        for (int i = 0; i < rects.Length; i++) any |= rects[i].IsDrawn;
        if (!any) return Empty(svg, width, height, missingLabel, theme);
        double lo = (double)geometry.Minimum, hi = (double)geometry.Maximum;
        svg.Add(Text(rightToLeft ? 24 : width - 24, 28, data.Unit, theme.Foreground, 11,
            rightToLeft ? "start" : "end", rightToLeft));
        foreach (double value in BarTicks(lo, hi))
        {
            double fraction = lo == hi ? .5 : (value - lo) / (hi - lo);
            string label = value.ToString("G4", CultureInfo.InvariantCulture);
            if (vertical)
            {
                double y = top + (1 - fraction) * ph;
                svg.Add(Line(left, y, left + pw, y, theme.Grid), Text(left - 8, y + 4, label, theme.Foreground, 11, "end"));
            }
            else
            {
                double x = left + fraction * pw;
                svg.Add(Line(x, top, x, top + ph, theme.Grid), Text(x, top + ph + 20, label, theme.Foreground, 11, "middle"));
            }
        }
        double zero = geometry.Zero;
        if (vertical) svg.Add(Line(left, top + (1 - zero) * ph, left + pw, top + (1 - zero) * ph, theme.Foreground));
        else svg.Add(Line(left + zero * pw, top, left + zero * pw, top + ph, theme.Foreground));

        for (int i = 0; i < rects.Length; i++)
        {
            BarRectangle r = rects[i];
            BarSegment s = geometry[i];
            if (!r.IsDrawn) continue;
            string caption = $"{data.Category(r.Category)} · {data.SeriesName(r.Series)}: {valueLabel?.Invoke(s.Value!.Value) ?? D(s.Value!.Value)} {data.Unit}";
            double x = left + r.X * pw, y = top + r.Y * ph, w = r.Width * pw, h = r.Height * ph;
            if (w == 0 || h == 0)
            {
                var marker = vertical ? Line(x, y, x + w, y, colors[r.Series % colors.Length]) :
                    Line(x, y, x, y + h, colors[r.Series % colors.Length]);
                marker.Add(new XElement(ns + "title", caption)); svg.Add(marker); continue;
            }
            svg.Add(new XElement(ns + "rect", new XAttribute("x", F(x)), new XAttribute("y", F(y)),
                new XAttribute("width", F(w)), new XAttribute("height", F(h)),
                new XAttribute("fill", colors[r.Series % colors.Length]),
                new XElement(ns + "title", caption)));
        }
        int step = vertical ? Math.Max(1, (int)Math.Ceiling(data.CategoryCount * 65d / pw)) :
            Math.Max(1, (int)Math.Ceiling(data.CategoryCount * 16d / ph));
        for (int c = 0; c < data.CategoryCount; c++)
        {
            bool incomplete = geometry.IsIncomplete(c);
            if (c % step != 0 && !incomplete) continue;
            int display = vertical && rightToLeft ? data.CategoryCount - 1 - c : c;
            string label = Clip(data.Category(c), vertical ? 14 : 20) + (incomplete ? " *" : "");
            var element = vertical
                ? Text(left + (display + .5) / data.CategoryCount * pw, top + ph + 20, label, theme.Foreground, 11, "middle", rightToLeft)
                : Text(left - 8, top + (display + .5) / data.CategoryCount * ph + 4, label, theme.Foreground, 11, "end", rightToLeft);
            element.Add(new XElement(ns + "title", data.Category(c) + (incomplete ? " · " + missingLabel : ""))); svg.Add(element);
        }
        double xLegend = left;
        double legendSlot = pw / (double)data.SeriesCount;
        for (int s = 0; s < data.SeriesCount; s++)
        {
            int index = rightToLeft ? data.SeriesCount - 1 - s : s;
            double x = xLegend + index * legendSlot;
            svg.Add(new XElement(ns + "rect", new XAttribute("x", F(x)), new XAttribute("y", 42),
                new XAttribute("width", 9), new XAttribute("height", 9), new XAttribute("rx", 2),
                new XAttribute("fill", colors[s % colors.Length])),
                Text(x + 13, 50, Clip(data.SeriesName(s), Math.Max(1, (int)((legendSlot - 18) / 6))), theme.Foreground, 11, "start", rightToLeft));
        }
        if (geometry.IncompleteCategoryCount > 0)
            svg.Add(Text(left, height - 8, "* " + missingLabel, theme.Foreground, 11, "start", rightToLeft));
        return svg.ToString(SaveOptions.DisableFormatting);
    }

    public static string RenderPie(PieGeometry geometry, string title, string description, double innerRadius = 0,
        int width = 700, int height = 400, ChartTheme? theme = null, bool rightToLeft = false,
        IReadOnlyList<string>? palette = null, Func<decimal, string>? valueLabel = null,
        string missingLabel = "Incomplete data", string emptyLabel = "No positive values")
    {
        ArgumentNullException.ThrowIfNull(geometry);
        if (!double.IsFinite(innerRadius) || innerRadius is < 0 or >= .9)
            throw new ArgumentOutOfRangeException(nameof(innerRadius));
        if (geometry.Data.CategoryCount > 16)
            throw new ArgumentException("At most 16 categories supported by this static pie legend.");
        theme ??= ChartTheme.Light;
        string[] colors = Palette(theme, palette);
        var svg = Canvas(width, height, title, $"{description} Unit: {geometry.Data.Unit}. Total: {(geometry.Total.HasValue ? D(geometry.Total.Value) : missingLabel)}.", theme, rightToLeft);
        svg.Add(Text(rightToLeft ? 24 : width - 24, 28, geometry.Data.Unit, theme.Foreground, 11,
            rightToLeft ? "start" : "end", rightToLeft));
        if (!geometry.IsComplete) return Empty(svg, width, height, missingLabel, theme);
        if (geometry.Count == 0) return Empty(svg, width, height, emptyLabel, theme);
        int legendWidth = width / 2;
        double plotWidth = width - legendWidth;
        double radius = Math.Min(plotWidth / 2 - 20, (height - 70) / 2d);
        if (radius < 20 || geometry.Data.CategoryCount * 19 > height - 62)
            throw new ArgumentException("Canvas is too small for pie geometry and legend.");
        double cx = rightToLeft ? width - plotWidth / 2 : plotWidth / 2, cy = (height + 35) / 2d;
        double inner = radius * innerRadius, side = rightToLeft ? 22 : plotWidth + 10;
        string Label(decimal v) => valueLabel?.Invoke(v) ?? D(v);
        for (int i = 0; i < geometry.Count; i++)
        {
            PieSlice slice = geometry[i];
            double a = slice.StartTurn * Math.Tau - Math.PI / 2;
            double b = (slice.StartTurn + slice.SweepTurn) * Math.Tau - Math.PI / 2;
            string color = colors[slice.Category % colors.Length];
            string caption = $"{geometry.Data.Category(slice.Category)}: {Label(slice.Value)} {geometry.Data.Unit}";
            XElement shape;
            if (geometry.Count == 1)
            {
                if (inner == 0) shape = new(ns + "circle", new XAttribute("cx", F(cx)), new XAttribute("cy", F(cy)),
                    new XAttribute("r", F(radius)), new XAttribute("fill", color));
                else shape = new(ns + "circle", new XAttribute("cx", F(cx)), new XAttribute("cy", F(cy)),
                    new XAttribute("r", F((radius + inner) / 2)), new XAttribute("stroke-width", F(radius - inner)),
                    new XAttribute("stroke", color), new XAttribute("fill", "none"));
            }
            else
            {
                string P(double r, double angle) => F(cx + r * Math.Cos(angle)) + " " + F(cy + r * Math.Sin(angle));
                string large = slice.SweepTurn > .5 ? "1" : "0";
                string path = inner == 0
                    ? $"M{F(cx)} {F(cy)} L{P(radius, a)} A{F(radius)} {F(radius)} 0 {large} 1 {P(radius, b)} Z"
                    : $"M{P(radius,a)} A{F(radius)} {F(radius)} 0 {large} 1 {P(radius,b)} L{P(inner,b)} A{F(inner)} {F(inner)} 0 {large} 0 {P(inner,a)} Z";
                // Rounded coordinates can collapse a nearly-full arc. Use two half-arcs for any > 180° segment.
                if (slice.SweepTurn > .5)
                {
                    double m = a + (b - a) / 2;
                    path = inner == 0
                        ? $"M{F(cx)} {F(cy)} L{P(radius,a)} A{F(radius)} {F(radius)} 0 0 1 {P(radius,m)} A{F(radius)} {F(radius)} 0 0 1 {P(radius,b)} Z"
                        : $"M{P(radius,a)} A{F(radius)} {F(radius)} 0 0 1 {P(radius,m)} A{F(radius)} {F(radius)} 0 0 1 {P(radius,b)} L{P(inner,b)} A{F(inner)} {F(inner)} 0 0 0 {P(inner,m)} A{F(inner)} {F(inner)} 0 0 0 {P(inner,a)} Z";
                }
                shape = new(ns + "path", new XAttribute("d", path), new XAttribute("fill", color));
            }
            shape.Add(new XElement(ns + "title", caption)); svg.Add(shape);
        }
        if (innerRadius >= .35)
        {
            svg.Add(Text(cx, cy - 3, Label(geometry.Total!.Value), theme.Foreground, 19, "middle"),
                Text(cx, cy + 15, geometry.Data.Unit, theme.Foreground, 11, "middle"));
        }
        for (int c = 0; c < geometry.Data.CategoryCount; c++)
        {
            decimal value = geometry.Data.Value(c, 0)!.Value;
            double y = 72 + c * 19;
            double percentage = (double)value / (double)geometry.Total!.Value * 100;
            svg.Add(new XElement(ns + "rect", new XAttribute("x", F(side)), new XAttribute("y", F(y - 10)),
                new XAttribute("rx", 2), new XAttribute("width", 9), new XAttribute("height", 9),
                new XAttribute("fill", colors[c % colors.Length])),
                Text(side + 14, y, Clip(geometry.Data.Category(c), Math.Max(3, (legendWidth - 120) / 7)), theme.Foreground, 11, "start", rightToLeft),
                Text(side + legendWidth - 28, y, Label(value) + " (" + percentage.ToString("0.#", CultureInfo.InvariantCulture) + "%)",
                    theme.Foreground, 11, "end"));
        }
        return svg.ToString(SaveOptions.DisableFormatting);
    }

    public static string RenderScatter(ScatterSeries series, ChartViewport viewport, string title, string description,
        int width = 800, int height = 400, ChartTheme? theme = null, bool rightToLeft = false,
        Func<double,string>? xLabel = null, Func<double,string>? yLabel = null)
    {
        ArgumentNullException.ThrowIfNull(series);
        if (series.Count > 50_000) throw new ArgumentException("Static SVG scatter is limited to 50,000 source observations. Use portable geometry for larger datasets.");
        theme ??= ChartTheme.Light;
        var svg = Canvas(width, height, title, description, theme, rightToLeft);
        const int left = 65, top = 57, bottom = 46, right = 25;
        int pw = width - left - right, ph = height - top - bottom;
        var points = new PlotPoint[series.Count];
        int count = series.FillVisible(viewport, points);
        if (count == 0) return Empty(svg, width, height, "No visible data", theme);
        Grid(svg, viewport, left, top, pw, ph, theme, xLabel, yLabel);
        for (int i = 0; i < count; i++)
        {
            PlotPoint p = points[i]; ChartPoint original = series[p.SourceIndex];
            svg.Add(new XElement(ns + "circle", new XAttribute("cx", F(left + p.X * pw)), new XAttribute("cy", F(top + p.Y * ph)),
                new XAttribute("r", "3.5"), new XAttribute("fill", theme.Accent), new XAttribute("fill-opacity", ".78"),
                new XElement(ns + "title", $"#{p.SourceIndex}: {xLabel?.Invoke(original.X) ?? N(original.X)}, {yLabel?.Invoke(original.Y) ?? N(original.Y)}")));
        }
        return svg.ToString(SaveOptions.DisableFormatting);
    }

    public static string RenderArea(AdaptiveSeries series, double minX, double maxX, string title, string description,
        int width = 800, int height = 380, ChartTheme? theme = null, bool rightToLeft = false,
        Func<double,string>? xLabel = null, Func<double,string>? yLabel = null) =>
        RenderTrend(series, minX, maxX, title, description, width, height, theme, rightToLeft, true, false, xLabel, yLabel);

    public static string RenderSparkline(AdaptiveSeries series, double minX, double maxX, string title, string description,
        int width = 240, int height = 72, ChartTheme? theme = null) =>
        RenderTrend(series, minX, maxX, title, description, width, height, theme, false, false, true, null, null);

    private static string RenderTrend(AdaptiveSeries series, double minX, double maxX, string title, string description,
        int width, int height, ChartTheme? theme, bool rightToLeft, bool area, bool sparkline,
        Func<double,string>? xLabel, Func<double,string>? yLabel)
    {
        ArgumentNullException.ThrowIfNull(series);
        theme ??= ChartTheme.Light;
        var svg = Canvas(width, height, title, description, theme, rightToLeft, sparkline);
        int left = sparkline ? 6 : 65, top = sparkline ? 6 : 55, right = sparkline ? 6 : 25, bottom = sparkline ? 6 : 45;
        int pw = width - left - right, ph = height - top - bottom;
        var scratch = new EnvelopeColumn[pw]; var vertices = new SeriesVertex[checked(pw * 4)];
        int count = SeriesGeometry.FillPath(series, minX, maxX, scratch, vertices);
        if (count == 0) return Empty(svg, width, height, "No data", theme);
        double low = area ? 0 : double.PositiveInfinity, high = area ? 0 : double.NegativeInfinity;
        for (int i = 0; i < count; i++) { low = Math.Min(low, vertices[i].Point.Y); high = Math.Max(high, vertices[i].Point.Y); }
        if (low == high)
        {
            double pad = Math.Max(1, Math.Abs(low) * .05);
            low = Math.Max(double.MinValue, low - pad); high = Math.Min(double.MaxValue, high + pad);
        }
        double X(double v) => left + (v - minX) / (maxX - minX) * pw;
        double Y(double v)
        {
            double delta = high - low;
            double fraction = double.IsFinite(delta) ? (v - low) / delta : (v / 2 - low / 2) / (high / 2 - low / 2);
            return top + (1 - Math.Clamp(fraction, 0, 1)) * ph;
        }
        if (!sparkline) Grid(svg, new(minX,maxX,low,high), left,top,pw,ph,theme,xLabel,yLabel);
        var line = new StringBuilder(); var fill = new StringBuilder(); var dots = new StringBuilder();
        int runStart = 0;
        for (int i = 0; i < count; i++)
        {
            SeriesVertex v = vertices[i];
            string x = F(X(v.Point.X)), y = F(Y(v.Point.Y));
            if (!v.ConnectFromPrevious)
            {
                if (area) CloseRun(i);
                runStart = i;
                line.Append('M').Append(x).Append(' ').Append(y).Append(' ');
                dots.Append('M').Append(x).Append(' ').Append(y).Append("h.01 ");
                if (area) fill.Append('M').Append(x).Append(' ').Append(F(Y(0))).Append(" L").Append(x).Append(' ').Append(y).Append(' ');
            }
            else
            {
                line.Append('L').Append(x).Append(' ').Append(y).Append(' ');
                if (area) fill.Append('L').Append(x).Append(' ').Append(y).Append(' ');
            }
        }
        if (area) { CloseRun(count); svg.Add(new XElement(ns+"path",new XAttribute("d",fill.ToString()),new XAttribute("fill",theme.Accent),new XAttribute("fill-opacity",".19"))); }
        svg.Add(Path(line.ToString(),theme.Accent,2.4),Path(dots.ToString(),theme.Accent,3.5));
        return svg.ToString(SaveOptions.DisableFormatting);

        void CloseRun(int exclusive)
        {
            if (exclusive <= runStart) return;
            fill.Append('L').Append(F(X(vertices[exclusive-1].Point.X))).Append(' ').Append(F(Y(0))).Append(" Z ");
        }
    }

    private static XElement Canvas(int width,int height,string title,string description,ChartTheme theme,bool rtl,bool compact=false)
    {
        ArgumentNullException.ThrowIfNull(title); ArgumentNullException.ThrowIfNull(description);
        if (width < (compact?80:300) || height < (compact?36:180) || width>8192 || height>8192)
            throw new ArgumentOutOfRangeException(nameof(width),"Canvas size outside supported range.");
        theme.Validate();
        var root=new XElement(ns+"svg",new XAttribute("width",width),new XAttribute("height",height),
            new XAttribute("viewBox",FormattableString.Invariant($"0 0 {width} {height}")),new XAttribute("role","img"),
            new XAttribute("aria-labelledby","chart-title chart-description"),
            new XElement(ns+"title",new XAttribute("id","chart-title"),title),
            new XElement(ns+"desc",new XAttribute("id","chart-description"),description),
            new XElement(ns+"rect",new XAttribute("width",width),new XAttribute("height",height),new XAttribute("fill",theme.Background)));
        if (!compact) root.Add(Text(rtl?width-24:24,28,title,theme.Foreground,18,rtl?"end":"start",rtl));
        return root;
    }

    private static string Empty(XElement svg,int width,int height,string label,ChartTheme theme)
    {
        svg.Add(Text(width/2d,height/2d,label,theme.Foreground,13,"middle"));
        return svg.ToString(SaveOptions.DisableFormatting);
    }

    private static void Grid(XElement svg,ChartViewport v,int left,int top,int pw,int ph,ChartTheme theme,
        Func<double,string>? xLabel,Func<double,string>? yLabel)
    {
        for(int tick=0;tick<=4;tick++)
        {
            double t=tick/4d;
            double x=left+t*pw,y=top+(1-t)*ph;
            double xv=Interpolate(v.MinX,v.MaxX,t),yv=Interpolate(v.MinY,v.MaxY,t);
            svg.Add(Line(left,y,left+pw,y,theme.Grid),Text(left-8,y+4,yLabel?.Invoke(yv)??N(yv),theme.Foreground,11,"end"),
                Text(x,top+ph+21,xLabel?.Invoke(xv)??N(xv),theme.Foreground,11,tick==0?"start":tick==4?"end":"middle"));
        }
    }

    private static IEnumerable<double> BarTicks(double min,double max)
    {
        if(min==max){yield return 0;yield break;}
        double raw=(max-min)/4;
        double magnitude=Math.Pow(10,Math.Floor(Math.Log10(raw)));
        double relative=raw/magnitude;
        double step=(relative<=1?1:relative<=2?2:relative<=5?5:10)*magnitude;
        int first=(int)Math.Ceiling(min/step),last=(int)Math.Floor(max/step);
        for(int i=first;i<=last;i++)
        {
            double value=i*step;
            if(value>=min && value<=max)yield return value;
        }
    }

    private static double Interpolate(double a,double b,double t) => t==0?a:t==1?b:a*(1-t)+b*t;
    private static XElement Line(double x1,double y1,double x2,double y2,string color) =>
        new(ns+"line",new XAttribute("x1",F(x1)),new XAttribute("y1",F(y1)),new XAttribute("x2",F(x2)),
            new XAttribute("y2",F(y2)),new XAttribute("stroke",color));
    private static XElement Path(string d,string stroke,double width) => new(ns+"path",new XAttribute("d",d),
        new XAttribute("fill","none"),new XAttribute("stroke",stroke),new XAttribute("stroke-width",F(width)),
        new XAttribute("stroke-linecap","round"),new XAttribute("stroke-linejoin","round"));
    private static XElement Text(double x,double y,string value,string color,int size,string anchor,bool rtl=false) =>
        new(ns+"text",new XAttribute("x",F(x)),new XAttribute("y",F(y)),new XAttribute("fill",color),new XAttribute("font-size",size),
            new XAttribute("font-family","system-ui, sans-serif"),new XAttribute("text-anchor",rtl?(anchor=="start"?"end":anchor=="end"?"start":anchor):anchor),
            new XAttribute("direction",rtl?"rtl":"ltr"),value);
    private static string[] Palette(ChartTheme theme,IReadOnlyList<string>? colors)
    {
        if (colors is null) return theme == ChartTheme.Dark ? darkPalette : lightPalette;
        if (colors.Count==0 || colors.Count>64) throw new ArgumentException("Palette must contain 1 to 64 colors.");
        string[] result=colors.ToArray();
        foreach(string color in result)
            if (color is null||color.Length!=7||color[0]!='#'||!color.AsSpan(1).ToString().All(Uri.IsHexDigit))
                throw new ArgumentException("Palette entries must be #RRGGBB.");
        return result;
    }
    private static string Clip(string value,int limit)
    {
        // Grapheme-safe truncation, not UTF-16 slicing.
        var indices=StringInfo.ParseCombiningCharacters(value);
        return indices.Length<=limit?value:value[..indices[Math.Max(0,limit-1)]]+"…";
    }
    private static string F(double value)=>value.ToString("0.###",CultureInfo.InvariantCulture);
    private static string N(double value)=>value.ToString("G4",CultureInfo.InvariantCulture);
    private static string D(decimal value)=>value.ToString(CultureInfo.InvariantCulture);
}
