using System.Xml.Linq;
using NkkinSoft.Charts;

var tests = new (string Name, Action Run)[]
{
    ("empty series and viewport", () => {
        var a = new AdaptiveSeries([]);
        var c = new EnvelopeColumn[7]; a.FillEnvelope(0, 10, c);
        Check(c.All(x => x.Count == 0 && x.Minimum == -1 && x.Missing == 0));
    }),
    ("input is snapshotted", () => {
        ChartPoint[] source = [new(0, 1), new(1, 2)];
        var a = new AdaptiveSeries(source); source[0] = new(0, 999); Equal(1d, a[0].Y);
    }),
    ("invalid coordinates rejected", () => {
        Throws<ArgumentException>(() => _ = new AdaptiveSeries([new(double.NaN, 4)]));
        Throws<ArgumentException>(() => _ = new AdaptiveSeries([new(double.PositiveInfinity, 4)]));
        Throws<ArgumentException>(() => _ = new AdaptiveSeries([new(1, double.NegativeInfinity)]));
        Throws<ArgumentException>(() => _ = new AdaptiveSeries([new(1, 1), new(1, 1)]));
        Throws<ArgumentException>(() => _ = new AdaptiveSeries([new(2, 1), new(1, 1)]));
    }),
    ("invalid viewport rejected", () => {
        var a = new AdaptiveSeries([]);
        Throws<ArgumentException>(() => a.FillEnvelope(0, 0, new EnvelopeColumn[1]));
        Throws<ArgumentException>(() => a.FillEnvelope(0, 10, []));
        Throws<ArgumentException>(() => a.FillEnvelope(double.MinValue, double.MaxValue, new EnvelopeColumn[1]));
        Throws<ArgumentException>(() => a.FillEnvelope(double.NaN, 10, new EnvelopeColumn[1]));
    }),
    ("exact half-open and inclusive-right partition", () => {
        var a = new AdaptiveSeries([new(-1, 8), new(0, 1), new(1, 2), new(2, 3), new(3, 4)]);
        var c = new EnvelopeColumn[2]; a.FillEnvelope(0, 2, c);
        Equal(new EnvelopeColumn(1, 2, 1, 1, 1, 1, 0), c[0]);
        Equal(new EnvelopeColumn(2, 4, 2, 2, 3, 3, 0), c[1]);
    }),
    ("missing values distinguished from zero", () => {
        var a = new AdaptiveSeries([new(0, double.NaN), new(1, 0), new(2, double.NaN)]);
        var c = new EnvelopeColumn[1]; a.FillEnvelope(0, 2, c);
        Equal(2, c[0].Missing); Equal(1, c[0].ValidCount); Equal(1, c[0].Minimum); Check(!c[0].CanConnect);
    }),
    ("all missing and interior empty summaries", () => {
        var a = new AdaptiveSeries(Enumerable.Range(0, 250).Select(i => new ChartPoint(i, double.NaN)).ToArray());
        Equal(new EnvelopeColumn(3, 211, -1, -1, -1, -1, 208), a.Summarize(3,211));
        Equal(new EnvelopeColumn(42, 42, -1, -1, -1, -1, 0), a.Summarize(42,42));
    }),
    ("spikes and tie order across block boundaries", () => {
        var p = Enumerable.Range(0, 300).Select(i => new ChartPoint(i, i == 64 || i == 128 ? 9000 : i == 63 || i == 190 ? -8000 : 5)).ToArray();
        var a = new AdaptiveSeries(p);
        Equal(new EnvelopeColumn(0, 300, 0, 63, 64, 299, 0), a.Summarize(0,300));
        Equal(new EnvelopeColumn(65, 250, 65, 190, 128, 249, 0), a.Summarize(65,250));
    }),
    ("zoomed viewport outside source", () => {
        var a = new AdaptiveSeries([new(100, 1), new(200, 2)]);
        var c = new EnvelopeColumn[5]; a.FillEnvelope(-10, 20, c); Check(c.All(x => x.Count == 0));
        a.FillEnvelope(201, 300, c); Check(c.All(x => x.Start == 2 && x.Count == 0));
    }),
    ("one point and narrow representable viewport", () => {
        double x = 1e100, next = double.BitIncrement(x);
        var a = new AdaptiveSeries([new(x, 1), new(next, 2)]);
        var c = new EnvelopeColumn[100]; a.FillEnvelope(x, next, c);
        Equal(2, c.Sum(q => q.Count)); Check(c.Select((v,i) => i == 0 || v.Start == c[i-1].EndExclusive).All(v => v));
    }),
    ("invalid source-index bounds rejected", () => {
        var a = new AdaptiveSeries([new(1, 2)]);
        Throws<ArgumentOutOfRangeException>(() => a.Summarize(-1, 1));
        Throws<ArgumentOutOfRangeException>(() => a.Summarize(0, 2));
        Throws<ArgumentOutOfRangeException>(() => a.Summarize(1, 0));
    }),
    ("randomized exact range oracle (10,000)", RandomRanges),
    ("randomized exact viewport oracle (2,000)", RandomViewports),
    ("large peak preservation and source partition", () => {
        var points = new ChartPoint[1_000_000];
        for (int i = 0; i < points.Length; i++) points[i] = new(i, i == 543210 ? 1e8 : i == 98765 ? -1e8 : 0);
        var a = new AdaptiveSeries(points); var c = new EnvelopeColumn[960];
        a.FillEnvelope(0, points.Length-1, c); Equal(points.Length, c.Sum(p => p.Count));
        Check(c.Any(p => p.Maximum == 543210)); Check(c.Any(p => p.Minimum == 98765));
    }),
    ("parallel queries produce exact results", () => {
        var a = new AdaptiveSeries(Enumerable.Range(0, 1024).Select(i => new ChartPoint(i, i % 7)).ToArray());
        Parallel.For(0, 32, i => { var c = new EnvelopeColumn[37]; a.FillEnvelope(i, 1023-i, c); Equal(1024-2*i, c.Sum(x=>x.Count)); });
    }),
    ("complete exact decimal contribution and evidence", () => {
        var r = Compare([O("p", "A", 0, 10.25m), O("c1", "A", 1, 20.50m), O("c2", "B", 1, 2.25m)], true);
        Equal(10.25m, r.Previous.Total); Equal(22.75m, r.Current.Total); Equal(12.50m, r.Delta);
        Equal("A", r.Groups[0].Group); Equal(10.25m, r.Groups[0].Delta); Equal("c1", r.Groups[0].CurrentEvidence[0].Id);
        Equal(0m, r.Groups[1].Previous.Total); Equal(12.50m, r.Groups.Sum(x => x.Delta));
    }),
    ("unknown by default; complete empty event log is zero", () => {
        var r = Compare([O("p", "A", 0, 5m), O("c", "A", 1, 8m)]);
        Equal(5m, r.Previous.KnownSubtotal); Equal<decimal?>(null, r.Delta);
        var empty = Compare([],true); Equal(0m, empty.Delta); Equal<decimal?>(null, empty.RelativeChange);
        Equal<decimal?>(null, Compare([]).Current.Total);
    }),
    ("missing observations invalidate only affected group/period", () => {
        var r = Compare([O("a", "A", 0, null), O("b", "A", 1, 3m), O("c", "B", 0, 2m), O("d", "B", 1, 4m)],true);
        Equal(1, r.Previous.MissingCount); Equal<decimal?>(null, r.Delta);
        Equal("B",r.Groups[0].Group); Equal(2m,r.Groups[0].Delta);
        Equal<decimal?>(null,r.Groups[1].Delta);
    }),
    ("units incompatible rather than silently added", () => {
        Throws<ArgumentException>(() => Compare([O("a", "A", 0, 5m), O("b","A",1,2m) with { Unit = "kg" }],true));
        // Out-of-window unit is not aggregated.
        Equal(0m, Compare([O("a","A",2,12m) with { Unit = "kg" }],true).Delta);
    }),
    ("duplicate evidence IDs rejected across all supplied data", () => {
        Throws<ArgumentException>(() => Compare([O("a","A",0,1m),O("a","B",2,2m)],true));
    }),
    ("invalid periods and evidence rejected", () => {
        Throws<ArgumentException>(() => ChartIntelligence.Compare([],new(Day(0),Day(2)),new(Day(1),Day(3)),"MAD",true));
        Throws<ArgumentException>(() => ChartIntelligence.Compare([],new(Day(1),Day(0)),new(Day(1),Day(2)),"MAD",true));
        Throws<ArgumentException>(() => Compare([O("","A",0,1m)],true));
        Throws<ArgumentException>(() => Compare([O("a"," ",0,1m)],true));
        Throws<ArgumentNullException>(() => Compare([null!],true));
    }),
    ("window boundaries compare instants not local labels", () => {
        var r = Compare([O("p","A",0,5m), O("c","A",1,7m) with { Time = Day(1).ToOffset(TimeSpan.FromHours(2)) }, O("excluded","A",2,99m)],true);
        Equal(5m,r.Previous.Total); Equal(7m,r.Current.Total);
    }),
    ("earlier and later periods may have a gap", () => {
        var r = ChartIntelligence.Compare([O("gap","A",1,100m),O("c","A",2,5m)],new(Day(0),Day(1)),new(Day(2),Day(3)),"MAD",true);
        Equal(0m,r.Previous.Total); Equal(5m,r.Current.Total);
    }),
    ("ordinal tie and deterministic evidence ordering", () => {
        Observation[] items = [O("z","Z",1,5m),O("b","A",1,-3m),O("a","A",1,-2m)];
        var a = Compare(items,true); var b = Compare(items.Reverse(),true);
        Equal("A",a.Groups[0].Group); Equal("a",a.Groups[0].CurrentEvidence[0].Id); Equal("b",a.Groups[0].CurrentEvidence[1].Id);
        Equal(string.Join(",",a.Groups.Select(g=>g.Group)),string.Join(",",b.Groups.Select(g=>g.Group)));
    }),
    ("negative or zero baseline has no relative change", () => {
        Equal<decimal?>(null,Compare([O("p","A",0,-5m),O("c","A",1,5m)],true).RelativeChange);
        Equal<decimal?>(null,Compare([O("c","A",1,5m)],true).RelativeChange);
        Equal(.5m, Compare([O("p","A",0,10m),O("c","A",1,15m)],true).RelativeChange);
    }),
    ("checked overflow fails instead of wrapping", () => {
        Throws<OverflowException>(() => Compare([O("a","A",1,decimal.MaxValue),O("b","A",1,1m)],true));
        Throws<OverflowException>(() => Compare([O("a","A",0,-decimal.MaxValue),O("b","A",1,decimal.MaxValue)],true));
        var r=Compare([O("p","A",0,1m), O("c","A",1,decimal.MaxValue)],true);
        Equal(decimal.MaxValue-1m,r.RelativeChange);
    }),
    ("exact additive totals reject silent decimal rounding and allow cancellation", () => {
        Throws<OverflowException>(()=>Compare([O("a","A",1,decimal.MaxValue),O("b","A",1,.1m)],true));
        Observation[] items=[O("a","A",1,decimal.MaxValue),O("b","A",1,decimal.MaxValue),O("c","A",1,-decimal.MaxValue)];
        Equal(decimal.MaxValue,Compare(items,true).Current.Total);
        Equal(decimal.MaxValue,Compare(items.Reverse(),true).Current.Total);
        var report=Compare([O("a","A",1,decimal.MaxValue)],true);
        Throws<OverflowException>(()=>report.Simulate("A",.1m,"MAD"));
        Throws<OverflowException>(()=>Compare([O("a","A",0,.1m),O("b","A",1,decimal.MaxValue)],true));
    }),
    ("randomized dense exact viewport oracle (200)", () => {
        var rnd=new Random(2245);
        for(int i=0;i<200;i++){
            var p=Data(rnd,rnd.Next(1000,10000));var a=new AdaptiveSeries(p);
            double lo=p[0].X,hi=p[^1].X;var c=new EnvelopeColumn[rnd.Next(1,4)];a.FillEnvelope(lo,hi,c);
            int pos=0;
            for(int k=0;k<c.Length;k++){
                int start=pos; double right=lo+(hi-lo)*((double)(k+1)/c.Length);
                while(pos<p.Length&&(k==c.Length-1?p[pos].X<=hi:p[pos].X<right))pos++;
                Equal(Oracle(p,start,pos),c[k]);
            }
        }
    }),
    ("what-if projection is unit checked, non-mutating and exact", () => {
        var items = new[]{O("p","A",0,2m),O("c","A",1,5m),O("b","B",1,2m)};
        var r=Compare(items,true); var s=r.Simulate("A",1.25m,"MAD");
        Equal(6.25m,s.ProjectedGroup); Equal(8.25m,s.ProjectedTotal); Equal(7m,r.Current.Total); Equal(5m,items[1].Value);
        Throws<ArgumentException>(()=>r.Simulate("A",1m,"kg")); Throws<ArgumentException>(()=>r.Simulate("X",1m,"MAD"));
        Throws<OverflowException>(()=>r.Simulate("A",decimal.MaxValue,"MAD"));
        Equal<decimal?>(null,Compare(items).Simulate("A",1m,"MAD").ProjectedTotal);
    }),
    ("SVG title escaped, accessible, no injected markup", () => {
        var root=XElement.Parse(SvgLineChart.Render(new AdaptiveSeries([new(1,2),new(2,3)]),1,2,"<& <script>","Description & data"));
        XNamespace ns="http://www.w3.org/2000/svg";
        Equal("<& <script>",root.Element(ns+"title")!.Value);
        Equal("img",root.Attribute("role")!.Value); Check(!root.Descendants(ns+"script").Any());
        Check(root.Descendants(ns+"path").Any());
    }),
    ("SVG gaps break lines and blank data has explicit state", () => {
        var svg=SvgLineChart.Render(new AdaptiveSeries([new(0,2),new(1,double.NaN),new(2,3)]),0,2,"Gaps","Missing center");
        XNamespace ns="http://www.w3.org/2000/svg";
        var root=XElement.Parse(svg); var d=root.Descendants(ns+"path").First().Attribute("d")!.Value; Equal(2,d.Count(c=>c=='M')); Equal(0,d.Count(c=>c=='L'));
        Check(SvgLineChart.Render(new AdaptiveSeries([new(0,double.NaN)]),0,1,"Empty","Missing").Contains("No data",StringComparison.Ordinal));
    }),
    ("SVG mixed bucket is conservative; does not bridge missing", () => {
        var points=new[]{new ChartPoint(0,1),new ChartPoint(.01,double.NaN),new ChartPoint(.02,2),new ChartPoint(100,3)};
        var root=XElement.Parse(SvgLineChart.Render(new AdaptiveSeries(points),0,100,"Gap","Missing",220,140));
        XNamespace ns="http://www.w3.org/2000/svg";
        Equal(0,root.Descendants(ns+"path").First().Attribute("d")!.Value.Count(c=>c=='L'));
    }),
    ("SVG extreme range/constant finite geometry and theme validation", () => {
        foreach (ChartPoint[] p in new ChartPoint[][] { [new(0,double.MaxValue),new(1,double.MinValue)], [new(0,double.MaxValue)], [new(0,0)] })
        {
            string svg=SvgLineChart.Render(new AdaptiveSeries(p),0,1,"Scale","Data",theme:ChartTheme.Dark);
            Check(!svg.Contains("Infinity",StringComparison.Ordinal)&&!svg.Contains("NaN",StringComparison.Ordinal)); _=XElement.Parse(svg);
        }
        Throws<ArgumentException>(()=>SvgLineChart.Render(new AdaptiveSeries([]),0,1,"X","Y",theme:new("url(foo)","#000000","#000000","#FFFFFF")));
    }),
    ("SVG culture independence and custom labels", () => {
        var prior=System.Globalization.CultureInfo.CurrentCulture;
        try {
            System.Globalization.CultureInfo.CurrentCulture=new("fr-FR");
            var root=XElement.Parse(SvgLineChart.Render(new AdaptiveSeries([new(0,1.5),new(1,2.75)]),0,1,"FR","Données",yLabel:y=>y.ToString("F1")));
            XNamespace ns="http://www.w3.org/2000/svg";
            Check(root.Descendants(ns+"text").Any(x=>x.Value=="1,5"));
            Check(!root.Descendants(ns+"path").First().Attribute("d")!.Value.Contains(','));
        } finally { System.Globalization.CultureInfo.CurrentCulture=prior; }
    })
};

tests = [.. tests, .. ChartGeometryTests.Cases, .. ChartFrameTests.Cases, .. GalleryNavigationTests.Cases];
int failures=0;
foreach (var (name,run) in tests)
{
    try { run(); Console.WriteLine("PASS "+name); }
    catch (Exception error) { failures++; Console.Error.WriteLine("FAIL "+name+": "+error); }
}
Console.WriteLine($"{tests.Length-failures}/{tests.Length} regression suites passed (.NET {Environment.Version}); 19,200 randomized exact oracle scenarios included.");
return failures==0?0:1;

static void Check(bool condition) { if (!condition) throw new InvalidOperationException("Condition failed."); }
static void Equal<T>(T expected,T actual) { if (!EqualityComparer<T>.Default.Equals(expected,actual)) throw new InvalidOperationException($"Expected {expected}; got {actual}."); }
static void Throws<T>(Action action) where T:Exception { try { action(); } catch (T) { return; } throw new InvalidOperationException($"Expected {typeof(T).Name}."); }
static DateTimeOffset Day(int n)=>new DateTimeOffset(2026,1,1,0,0,0,TimeSpan.Zero).AddDays(n);
static Observation O(string id,string group,int day,decimal? value)=>new(id,group,Day(day),"MAD",value);
static InsightReport Compare(IEnumerable<Observation> items,bool complete=false)=>ChartIntelligence.Compare(items,new(Day(0),Day(1)),new(Day(1),Day(2)),"MAD",complete);

static EnvelopeColumn Oracle(ChartPoint[] p,int start,int end)
{
    int first=-1,min=-1,max=-1,last=-1,missing=0;
    for (int i=start;i<end;i++)
    {
        if(double.IsNaN(p[i].Y)){missing++;continue;}
        if(first<0){first=i;min=i;max=i;}
        if(p[i].Y<p[min].Y)min=i;
        if(p[i].Y>p[max].Y)max=i;
        last=i;
    }
    return new(start,end,first,min,max,last,missing);
}
static ChartPoint[] Data(Random r,int length)
{
    var p=new ChartPoint[length];
    double x=-100;
    for(int i=0;i<length;i++){x+=r.Next(1,20)*.25;p[i]=new(x,r.Next(7)==0?double.NaN:r.Next(-10,11));}
    return p;
}
static void RandomRanges()
{
    var r=new Random(1771);
    for(int n=0;n<100;n++)
    {
        ChartPoint[] p=Data(r,r.Next(0,1800)); var a=new AdaptiveSeries(p);
        for(int i=0;i<100;i++){int start=r.Next(0,p.Length+1),end=r.Next(start,p.Length+1);Equal(Oracle(p,start,end),a.Summarize(start,end));}
    }
}
static void RandomViewports()
{
    var r=new Random(8021);
    for(int n=0;n<100;n++)
    {
        ChartPoint[] p=Data(r,r.Next(0,1600));var a=new AdaptiveSeries(p);
        for(int i=0;i<20;i++)
        {
            double lo=r.Next(-150,5000)*.25,hi=lo+r.Next(1,1000)*.25;
            var c=new EnvelopeColumn[r.Next(1,128)];a.FillEnvelope(lo,hi,c);
            int pos=0;while(pos<p.Length&&p[pos].X<lo)pos++;
            for(int k=0;k<c.Length;k++)
            {
                int start=pos;double right=lo+(hi-lo)*((double)(k+1)/c.Length);
                while(pos<p.Length&&(k==c.Length-1?p[pos].X<=hi:p[pos].X<right))pos++;
                Equal(Oracle(p,start,pos),c[k]);
            }
        }
    }
}
