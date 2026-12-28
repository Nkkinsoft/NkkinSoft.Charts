using NkkinSoft.Charts;

internal static class ChartFrameTests
{
    public static (string Name,Action Run)[] Cases =>
    [
        ("frame line exact coordinates and evidence", Line),
        ("frame mixed-gap area retains zero baseline and no fabricated edges", Area),
        ("frame missing/empty and negative extrema", Empty),
        ("frame extreme finite Y remains finite", Extreme),
        ("frame bars signed geometry, exact decimal and grouped RTL", Bars),
        ("frame incomplete stacked categories not selectable", Incomplete),
        ("frame zero marker hit only with tolerance", Zero),
        ("frame scatter source identity, duplicate tie and missing", Scatter),
        ("frame donut hole, slice boundaries and non-square bounds", Pie),
        ("frame pie unknown/zero no evidence", EmptyPie),
        ("frame evidence traversal and invalid input", Traversal),
        ("frame evidence description rejects forged data", Forged),
        ("frame randomized scatter nearest hit oracle (2,000)", RandomScatter),
        ("frame randomized bar center hit oracle (1,000)", RandomBar)
    ];

    private static void Check(bool condition) { if(!condition)throw new InvalidOperationException("Condition failed."); }
    private static void Equal<T>(T a,T b) { if(!EqualityComparer<T>.Default.Equals(a,b))throw new InvalidOperationException($"Expected {a}, got {b}."); }
    private static void Near(double a,double b,double tolerance=1e-9) { if(!double.IsFinite(b)||Math.Abs(a-b)>tolerance)throw new InvalidOperationException($"Expected {a}, got {b}."); }
    private static void Throws<T>(Action action) where T:Exception { try{action();}catch(T){return;}throw new InvalidOperationException($"Expected {typeof(T).Name}."); }
    private static ChartRect Plot => new(10,20,300,200);
    private static CategoryData Data(string[] names,params decimal?[][] values) =>
        new(names,values.Select((v,i)=>new CategorySeries("S"+i,"MAD",v)).ToArray(),"MAD");

    private static void Line()
    {
        var model=new TrendChartModel("Trend","Evidence",new AdaptiveSeries([new(0,-10),new(1,30),new(2,10)]),0,2,yUnit:"MAD");
        var f=ChartFrame.Create(model,Plot);Equal(3,f.EvidenceCount);
        Near(10,f.Points[0].X);Near(220,f.Points[0].Y);Near(160,f.Points[1].X);Near(20,f.Points[1].Y);
        Equal(new ChartHit(ChartKind.Line,1,-1,-1,new ChartPoint(1,30),null),f.HitTest(160,20,0)!.Value);
        Check(f.DescribeHit(f.EvidenceAt(1)).Contains("30 MAD",StringComparison.Ordinal));
        Equal<ChartHit?>(null,f.HitTest(4,20,100));
        Equal<ChartHit?>(null,f.HitTest(80,80,2));
    }

    private static void Area()
    {
        var model=new TrendChartModel("Area","Gaps",new AdaptiveSeries([new(0,-2),new(.01,double.NaN),new(.02,4),new(1,5)]),0,1,ChartKind.Area);
        var f=ChartFrame.Create(model,new ChartRect(0,0,2,100));
        Equal(3,f.EvidenceCount);Equal(1,f.MissingCount);
        Check(f.Points.ToArray().All(x=>!x.ConnectFromPrevious));Near(100*(5d/7),f.ZeroPosition);
        Equal(-2d,f.MinimumY);Equal(5d,f.MaximumY);
    }

    private static void Empty()
    {
        var a=ChartFrame.Create(new TrendChartModel("Empty","",new AdaptiveSeries([new(0,double.NaN)]),0,1),Plot);
        Check(!a.HasData);Equal(1,a.MissingCount);Equal<ChartHit?>(null,a.HitTest(50,50));
        var b=ChartFrame.Create(new TrendChartModel("Area","",new AdaptiveSeries([new(0,-3),new(1,-2)]),0,1,ChartKind.Area),Plot);
        Equal(-3d,b.MinimumY);Equal(0d,b.MaximumY);Near(20,b.ZeroPosition);
    }

    private static void Extreme()
    {
        var f=ChartFrame.Create(new TrendChartModel("Extreme","",new AdaptiveSeries([new(0,double.MinValue),new(1,double.MaxValue)]),0,1),Plot);
        Near(220,f.Points[0].Y);Near(20,f.Points[1].Y);
        var same=ChartFrame.Create(new TrendChartModel("Constant","",new AdaptiveSeries([new(0,double.MaxValue)]),0,1),Plot);
        Check(double.IsFinite(same.Points[0].Y));
    }

    private static void Bars()
    {
        var g=new BarGeometry(Data(["A","B"],[4.125m,5m],[-2.25m,3m]),BarLayout.Grouped);
        var model=new BarChartModel("Bars","",g);
        var a=ChartFrame.Create(model,Plot);var b=ChartFrame.Create(model,Plot,true);
        Equal(4,a.EvidenceCount);
        foreach(ChartFrameBar bar in a.Bars)
        {
            ChartHit h=a.HitTest(bar.Bounds.X+bar.Bounds.Width/2,bar.Bounds.Y+bar.Bounds.Height/2,0)!.Value;
            Equal(bar.Evidence.Value,h.Value);Equal(bar.SourceIndex,h.SourceIndex);
        }
        for(int i=0;i<a.Bars.Length;i++)Near(Plot.X+Plot.Right-a.Bars[i].Bounds.Right,b.Bars[i].Bounds.X);
        Check(a.DescribeHit(a.EvidenceAt(0)).Contains("4.125 MAD",StringComparison.Ordinal));
        var horizontal=ChartFrame.Create(new BarChartModel("Bars","",g,BarOrientation.Horizontal),Plot);
        foreach(ChartFrameBar bar in horizontal.Bars)
            Equal(bar.SourceIndex,horizontal.HitTest(bar.Bounds.X+bar.Bounds.Width/2,bar.Bounds.Y+bar.Bounds.Height/2,0)!.Value.SourceIndex);
    }

    private static void Incomplete()
    {
        var f=ChartFrame.Create(new BarChartModel("Stack","",new(Data(["A","B"],[4m,5m],[null,3m]),BarLayout.Stacked)),Plot);
        Equal(2,f.EvidenceCount);Equal(1,f.MissingCount);
        Check(f.Bars.ToArray().All(b=>b.Evidence.Category==1));
        Equal<ChartHit?>(null,f.HitTest(80,100,0));
    }

    private static void Zero()
    {
        var f=ChartFrame.Create(new BarChartModel("Zero","",new(Data(["A"],[0m]),BarLayout.Grouped)),Plot);
        var b=f.Bars[0].Bounds;
        Near(0,b.Height);
        Equal(0m,f.HitTest(b.X+b.Width/2,b.Y+2,3)!.Value.Value);
        Equal<ChartHit?>(null,f.HitTest(b.X+b.Width/2,b.Y+4,3));
    }

    private static void Scatter()
    {
        var model=new ScatterChartModel("Scatter","",new ScatterSeries([new(1,1),new(1,1),new(2,double.NaN),new(9,9)]),new(0,2,0,2));
        var f=ChartFrame.Create(model,Plot);
        Equal(2,f.EvidenceCount);Equal(1,f.MissingCount);
        Equal(0,f.HitTest(160,120,0)!.Value.SourceIndex);
        Equal(1,f.EvidenceAt(1).SourceIndex);
        Equal<ChartHit?>(null,f.HitTest(200,170,1));
    }

    private static void Pie()
    {
        var f=ChartFrame.Create(new PieChartModel("Donut","",new(Data(["A","B"],[1m,3m])),.5),Plot);
        Near(200,f.Circle.Width);Near(60,f.Circle.X);
        Equal<ChartHit?>(null,f.HitTest(160,120));
        Equal<ChartHit?>(null,f.HitTest(15,120));
        Equal(0,f.HitTest(160,45)!.Value.Category);
        Equal(1,f.HitTest(235,120)!.Value.Category);
        Equal(1m,f.HitTest(160,45)!.Value.Value);
        Check(f.AccessibilitySummary.Contains("4 MAD",StringComparison.Ordinal));
    }

    private static void EmptyPie()
    {
        var f=ChartFrame.Create(new PieChartModel("Incomplete","",new(Data(["A","B"],[4m,null]))),Plot);
        Equal(0,f.EvidenceCount);Equal(1,f.MissingCount);Check(!f.HasData);
        var z=ChartFrame.Create(new PieChartModel("Zero","",new(Data(["A"],[0m]))),Plot);
        Check(!z.HasData);Equal(0,z.MissingCount);
    }

    private static void Traversal()
    {
        var f=ChartFrame.Create(new TrendChartModel("Line","",new AdaptiveSeries([new(0,1)]),0,1),Plot);
        Equal(0,f.EvidenceAt(0).SourceIndex);
        Throws<ArgumentOutOfRangeException>(()=>f.EvidenceAt(-1));
        Throws<ArgumentOutOfRangeException>(()=>f.EvidenceAt(1));
        Throws<ArgumentOutOfRangeException>(()=>f.HitTest(double.NaN,1));
        Throws<ArgumentOutOfRangeException>(()=>f.HitTest(1,1,-1));
        Throws<ArgumentException>(()=>ChartFrame.Create(f.Model,new ChartRect(0,0,0,1)));
    }

    private static void Forged()
    {
        var f=ChartFrame.Create(new BarChartModel("Bar","",new(Data(["A"],[4m]),BarLayout.Grouped)),Plot);
        Throws<ArgumentException>(()=>f.DescribeHit(new(ChartKind.Bars,0,0,0,null,99m)));
        var s=ChartFrame.Create(new TrendChartModel("Trend","",new AdaptiveSeries([new(0,1)]),0,1),Plot);
        Throws<ArgumentException>(()=>s.DescribeHit(new(ChartKind.Line,0,-1,-1,new ChartPoint(0,9),null)));
    }

    private static void RandomScatter()
    {
        var random=new Random(4231);
        ChartPoint[] source=Enumerable.Range(0,200).Select(_=>new ChartPoint(random.Next(0,101),random.Next(0,101))).ToArray();
        var f=ChartFrame.Create(new ScatterChartModel("Scatter","",new(source),new(0,100,0,100)),Plot);
        for(int t=0;t<2000;t++)
        {
            double x=10+random.NextDouble()*300,y=20+random.NextDouble()*200,r=random.Next(1,25);
            int best=-1;double distance=r;
            for(int i=0;i<source.Length;i++)
            {
                double dx=10+source[i].X*3-x,dy=220-source[i].Y*2-y,d=Math.Sqrt(dx*dx+dy*dy);
                if(d<distance||(d==distance&&(best<0||i<best))){best=i;distance=d;}
            }
            Equal(best,f.HitTest(x,y,r)?.SourceIndex??-1);
        }
    }

    private static void RandomBar()
    {
        var random=new Random(928);
        for(int i=0;i<1000;i++)
        {
            var a=Enumerable.Range(0,3).Select(_=>(decimal?)random.Next(1,100)).ToArray();
            var b=Enumerable.Range(0,3).Select(_=>(decimal?)-random.Next(1,50)).ToArray();
            var model=new BarChartModel("random","",new(Data(["A","B","C"],a,b),i%2==0?BarLayout.Grouped:BarLayout.Stacked),
                i%3==0?BarOrientation.Horizontal:BarOrientation.Vertical);
            var f=ChartFrame.Create(model,Plot,i%2==0);
            foreach(ChartFrameBar r in f.Bars)
                Equal(r.SourceIndex,f.HitTest(r.Bounds.X+r.Bounds.Width/2,r.Bounds.Y+r.Bounds.Height/2,0)!.Value.SourceIndex);
        }
    }
}
