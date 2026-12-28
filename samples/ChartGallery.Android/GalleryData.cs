using NkkinSoft.Charts;

namespace ChartGallery;

/// <summary>Shared exact chart catalog. Both gallery apps create one real view per entry.</summary>
internal sealed record GalleryEntry(string Name, ChartModel Model, bool RequiresRtl = false, int HeightDp = 320);

internal static class GalleryData
{
    public static IReadOnlyList<GalleryEntry> Entries { get; } = Build();

    private static IReadOnlyList<GalleryEntry> Build()
    {
        ChartPoint[] points=[new(0,110),new(1,180),new(2,140),new(3,360),new(4,260),new(5,double.NaN),new(6,420),new(7,290),new(8,480),new(9,320)];
        var series=new AdaptiveSeries(points);
        CategoryData movement=new(["Dairy","Pantry","Household","Hardware"],[
            new("Received","MAD",[540m,420m,150m,260m]),new("Removed","MAD",[-240m,-180m,-70m,-100m])],"MAD");
        CategoryData health=new(["Healthy","Low stock","Out of stock"],[new("Products","products",[149m,23m,8m])],"products");
        CategoryData value=new(["Dairy","Pantry","Household","Hardware"],[
            new("Value","MAD",[540m,420m,150m,260m])],"MAD");
        CategoryData arabic=new(["الألبان","البقالة","المنزل","الأدوات"],[
            new("الوارد","درهم",[540m,420m,150m,260m]),new("الصادر","درهم",[-240m,-180m,-70m,-100m])],"درهم");
        GalleryEntry[] entries =
        [
            new("Line chart",new TrendChartModel("Receiving cost","Synthetic 10-day trend · missing day stays a gap",series,0,9,ChartKind.Line,"day","MAD")),
            new("Area chart",new TrendChartModel("Receiving cost","Area uses a zero baseline; no fabricated missing data",series,0,9,ChartKind.Area,"day","MAD")),
            new("Grouped columns",new BarChartModel("Inventory movements","Incoming and outgoing value · MAD",new(movement,BarLayout.Grouped),BarOrientation.Vertical)),
            new("Grouped bars",new BarChartModel("Inventory movements","Horizontal grouped values · MAD",new(movement,BarLayout.Grouped),BarOrientation.Horizontal)),
            new("Stacked columns",new BarChartModel("Movement composition","Diverging signed values · MAD",new(movement,BarLayout.Stacked),BarOrientation.Vertical)),
            new("Stacked bars",new BarChartModel("Movement composition","Horizontal diverging signed values · MAD",new(movement,BarLayout.Stacked),BarOrientation.Horizontal)),
            new("Donut chart",new PieChartModel("Stock health","180 synthetic products · dashboard",new(health),.6)),
            new("Pie chart",new PieChartModel("Inventory value","Synthetic purchase-cost totals in MAD",new(value))),
            new("Scatter chart",new ScatterChartModel("Quantity vs purchase value","Each point represents one synthetic product",new ScatterSeries([new(10,95),new(22,165),new(25,180),new(39,220),new(42,250),new(48,290),new(55,350),new(21,320)]),new(0,60,0,400),"pieces","MAD")),
            new("Sparkline",new TrendChartModel("Receiving trend","Compact peak-preserving trend",series,0,9,ChartKind.Sparkline),HeightDp:112),
            new("RTL Arabic columns",new BarChartModel("حركة المخزون","بيانات توضيحية بالدرهم",new(arabic,BarLayout.Grouped)),RequiresRtl:true)
        ];
        return Array.AsReadOnly(entries);
    }
}

/// <summary>Shared selector state; the selected item is always the same model attached to its chart card.</summary>
internal sealed class GalleryNavigation
{
    public int Index { get; private set; }
    public GalleryEntry Current=>GalleryData.Entries[Index];
    public bool CanPrevious=>Index>0;
    public bool CanNext=>Index<GalleryData.Entries.Count-1;
    public GalleryEntry Select(int index)
    {
        if((uint)index>=(uint)GalleryData.Entries.Count)throw new ArgumentOutOfRangeException(nameof(index));
        Index=index;return Current;
    }
    public GalleryEntry Move(int delta)=>Select((int)Math.Clamp((long)Index+delta,0,GalleryData.Entries.Count-1));
}

internal readonly record struct GalleryFrameCheck(string Name, bool Passed, string Detail);

/// <summary>Checks actual laid-out frames, not just selected picker names or declared model types.</summary>
internal static class GalleryDiagnostics
{
    public static GalleryFrameCheck[] Check(Func<int,ChartFrame?> getFrame)
    {
        ArgumentNullException.ThrowIfNull(getFrame);
        var checks=new GalleryFrameCheck[GalleryData.Entries.Count];
        for(int i=0;i<checks.Length;i++)
        {
            GalleryEntry entry=GalleryData.Entries[i];
            ChartFrame? frame=getFrame(i);
            if(frame is null)
            {checks[i]=new(entry.Name,false,"No frame yet — chart not laid out");continue;}
            bool correct=ReferenceEquals(frame.Model,entry.Model)&&frame.Model.Kind==entry.Model.Kind;
            bool geometry=entry.Model.Kind switch
            {
                ChartKind.Line or ChartKind.Area or ChartKind.Sparkline or ChartKind.Scatter
                    =>frame.Points.Length>0&&frame.Bars.Length==0&&frame.Slices.Length==0,
                ChartKind.Bars=>frame.Bars.Length>0&&frame.Points.Length==0&&frame.Slices.Length==0,
                ChartKind.Pie or ChartKind.Donut=>frame.Slices.Length>0&&frame.Points.Length==0&&frame.Bars.Length==0,
                _=>false
            };
            bool passed=correct&&geometry&&frame.HasData&&(!entry.RequiresRtl||frame.RightToLeft);
            string detail=passed?$"{frame.Model.Kind} · {frame.EvidenceCount} evidence items":
                $"Expected {entry.Model.Kind}; actual {frame.Model.Kind}, evidence: {frame.EvidenceCount}, correct model: {correct}, geometry: {geometry}";
            checks[i]=new(entry.Name,passed,detail);
        }
        return checks;
    }

    public static string Report(Func<int,ChartFrame?> getFrame)
    {
        GalleryFrameCheck[] checks=Check(getFrame);
        return $"{checks.Count(x=>x.Passed)}/{checks.Length} chart frames correct\n"+
            string.Join("\n",checks.Select((c,i)=>$"{i+1:00}. {(c.Passed?"OK":"CHECK")} {c.Name} — {c.Detail}"));
    }
}
