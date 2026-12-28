using NkkinSoft.Charts;
using System.Xml.Linq;

internal static class ChartGeometryTests
{
    public static (string Name, Action Run)[] Cases =>
    [
        ("category snapshots and validation", CategoryValidation),
        ("grouped source coordinates, signs, zeros and unknowns", Grouped),
        ("diverging stack exact endpoints, independent signs", Stacked),
        ("incomplete stacked category is entirely suppressed", MissingStack),
        ("stacking rejects unrepresentable exact endpoint", StackOverflow),
        ("RTL mirrors vertical category and series geometry only", RightToLeft),
        ("zero and extreme decimal range produces finite coordinates", Extreme),
        ("bar buffer and orientation/gap validation", InvalidBarArguments),
        ("randomized grouped and stacked geometry oracle (1,000)", RandomBars),
        ("pie geometry exact totals and positive sweep", Pie),
        ("pie incomplete, empty, zero, negative and mixed series", InvalidPie),
        ("pie tiny fraction remains positive", PieTiny),
        ("randomized pie fraction and ordering oracle (1,000)", RandomPie),
        ("scatter input copied, duplicates retained, missing omitted", Scatter),
        ("scatter viewport and buffer validation", InvalidScatter),
        ("randomized scatter visibility oracle (1,000)", RandomScatter),
        ("portable path chronological extrema and exact source indices", Path),
        ("portable path never connects mixed or empty-missing buckets", PathMissing),
        ("randomized adaptive path independent envelope oracle (1,000)", RandomPath),
        ("SVG grouped and stacked bars render signs and evidence", SvgBars),
        ("SVG RTL and custom palette validation", SvgRtl),
        ("SVG pie/donut single, multi, tiny, empty complete/incomplete", SvgPie),
        ("SVG scatter filtering, axes, escaped text and source identity", SvgScatter),
        ("SVG area has zero baseline and gaps create separate subpaths", SvgArea),
        ("SVG sparkle compact layout, singleton and extreme geometry", SvgSparkline),
        ("SVG zero values and empty category data do not invent values", SvgNoData)
    ];

    private static CategoryData Make(string[] categories, params decimal?[][] values) => new(categories,
        values.Select((v,i)=>new CategorySeries("S"+i,"MAD",v)).ToArray(),"MAD");
    private static void Check(bool condition) { if(!condition)throw new InvalidOperationException("Condition failed."); }
    private static void Equal<T>(T a,T b) { if(!EqualityComparer<T>.Default.Equals(a,b))throw new InvalidOperationException($"Expected {a}, got {b}."); }
    private static void Near(double a,double b,double epsilon=1e-10) { if(!double.IsFinite(b)||Math.Abs(a-b)>epsilon)throw new InvalidOperationException($"Expected {a}, got {b}."); }
    private static void Throws<T>(Action fn) where T:Exception { try{fn();}catch(T){return;}throw new InvalidOperationException($"Expected {typeof(T).Name}."); }
    private static XNamespace Ns => "http://www.w3.org/2000/svg";

    private static void CategoryValidation()
    {
        string[] labels=["a","b"];decimal?[] input=[1m,2m];
        var data=Make(labels,input); labels[0]="changed";input[0]=99m;
        Equal("a",data.Category(0));Equal(1m,data.Value(0,0));
        Throws<ArgumentException>(()=>Make(["x","x"],[1m,2m]));
        Throws<ArgumentException>(()=>Make(["a"],[1m,2m]));
        Throws<ArgumentException>(()=>new CategoryData(["A"],[new("Q","kg",[1m])],"MAD"));
        Throws<ArgumentException>(()=>new CategoryData(["A"],[new("Q","MAD",[1m]),new("Q","MAD",[2m])],"MAD"));
        Throws<ArgumentOutOfRangeException>(()=>data.Value(0,1));
        Throws<ArgumentOutOfRangeException>(()=>data.Value(-1,0));
    }
    private static void Grouped()
    {
        var g=new BarGeometry(Make(["A","B"],[5m,null],[-3m,0m]),BarLayout.Grouped);
        Equal(-3m,g.Minimum);Equal(5m,g.Maximum);Equal(1,g.IncompleteCategoryCount);
        Equal(new BarSegment(0,0,5m,0m,5m),g[0]);Equal(new BarSegment(0,1,-3m,0m,-3m),g[1]);
        Equal(new BarSegment(1,0,null,null,null),g[2]);Check(g[3].IsDrawn);
        BarRectangle[] r=new BarRectangle[g.Count];g.FillRectangles(r);
        Near(.625,r[0].Height);Near(.375,r[1].Height);Check(!r[2].IsDrawn);Near(0,r[3].Height);
        g.FillRectangles(r,BarOrientation.Horizontal);Near(.625,r[0].Width);Near(.375,r[1].Width);
    }
    private static void Stacked()
    {
        var g=new BarGeometry(Make(["A"],[3.25m],[-4m],[2.25m],[-1m]),BarLayout.Stacked);
        Equal(5.5m,g.Maximum);Equal(-5m,g.Minimum);
        Equal(new BarSegment(0,2,2.25m,3.25m,5.5m),g[2]);
        Equal(new BarSegment(0,3,-1m,-4m,-5m),g[3]);
        var r=new BarRectangle[g.Count];g.FillRectangles(r);
        Near(r[0].X,r[3].X);Near(r[2].Y+r[2].Height,r[0].Y);
        Near(r[1].Y+r[1].Height,r[3].Y);
    }
    private static void MissingStack()
    {
        var g=new BarGeometry(Make(["A","B"],[100m,2m],[null,3m]),BarLayout.Stacked);
        Equal(5m,g.Maximum);Check(!g[0].IsDrawn&&!g[1].IsDrawn);Equal(100m,g[0].Value);
        Check(g.IsIncomplete(0));Check(!g.IsIncomplete(1));Equal(1,g.IncompleteCategoryCount);
    }
    private static void StackOverflow()
    {
        Throws<OverflowException>(()=>new BarGeometry(Make(["a"],[decimal.MaxValue],[.1m]),BarLayout.Stacked));
        var group=new BarGeometry(Make(["a"],[decimal.MaxValue],[.1m]),BarLayout.Grouped);
        Equal(decimal.MaxValue,group.Maximum);
    }
    private static void RightToLeft()
    {
        var g=new BarGeometry(Make(["a","b","c"],[1m,2m,3m],[3m,4m,5m]),BarLayout.Grouped);
        var a=new BarRectangle[g.Count];var b=new BarRectangle[g.Count];
        g.FillRectangles(a);g.FillRectangles(b,rightToLeft:true);
        for(int i=0;i<a.Length;i++){Near(1-a[i].X-a[i].Width,b[i].X);Near(a[i].Y,b[i].Y);}
        g.FillRectangles(a,BarOrientation.Horizontal);g.FillRectangles(b,BarOrientation.Horizontal,rightToLeft:true);
        Check(a.SequenceEqual(b));
    }
    private static void Extreme()
    {
        var g=new BarGeometry(Make(["A"],[decimal.MinValue],[decimal.MaxValue]),BarLayout.Grouped);
        var r=new BarRectangle[g.Count];g.FillRectangles(r);Near(.5,r[0].Height);Near(.5,r[1].Height);
        var z=new BarGeometry(Make(["A"],[0m]),BarLayout.Stacked);z.FillRectangles(r);Near(.5,r[0].Y);Near(0,r[0].Height);
        Near(.5,BarGeometry.Normalize(decimal.MaxValue-1,decimal.MaxValue-2,decimal.MaxValue));
    }
    private static void InvalidBarArguments()
    {
        var g=new BarGeometry(Make(["a"],[1m]),BarLayout.Grouped);
        Throws<ArgumentException>(()=>g.FillRectangles([]));
        Throws<ArgumentOutOfRangeException>(()=>g.FillRectangles(new BarRectangle[1],orientation:(BarOrientation)99));
        Throws<ArgumentOutOfRangeException>(()=>g.FillRectangles(new BarRectangle[1],categoryGap:double.NaN));
        Throws<ArgumentOutOfRangeException>(()=>g.FillRectangles(new BarRectangle[1],seriesGap:1));
    }
    private static void RandomBars()
    {
        Random r=new(7391);
        for(int test=0;test<1000;test++)
        {
            int nc=r.Next(0,18),ns=r.Next(1,6);
            string[] cats=Enumerable.Range(0,nc).Select(i=>"C"+i).ToArray();
            decimal?[][] matrix=Enumerable.Range(0,ns).Select(_=>Enumerable.Range(0,nc).Select(_=>r.Next(9)==0?(decimal?)null:r.Next(-200,201)/10m).ToArray()).ToArray();
            var data=Make(cats,matrix);
            foreach(BarLayout layout in Enum.GetValues<BarLayout>())
            {
                var g=new BarGeometry(data,layout);decimal low=0,high=0;
                var rects=new BarRectangle[g.Count];g.FillRectangles(rects);
                for(int c=0;c<nc;c++)
                {
                    bool missing=matrix.Any(v=>!v[c].HasValue);
                    for(int s=0;s<ns;s++)
                    {
                        decimal? v=matrix[s][c];int index=c*ns+s;
                        if(v==null||layout==BarLayout.Stacked&&missing){Check(!g[index].IsDrawn&&!rects[index].IsDrawn);continue;}
                        decimal a=layout==BarLayout.Grouped?0:Enumerable.Range(0,s).Select(i=>matrix[i][c]!.Value).Where(x=>v>=0?x>=0:x<0).Sum();
                        decimal b=a+v.Value;
                        Equal(new BarSegment(c,s,v,a,b),g[index]);
                        low=Math.Min(low,Math.Min(a,b));high=Math.Max(high,Math.Max(a,b));
                        Check(rects[index].IsDrawn&&rects[index].X>=0&&rects[index].Y>=0&&rects[index].X+rects[index].Width<=1+1e-10&&rects[index].Y+rects[index].Height<=1+1e-10);
                    }
                }
                Equal(low,g.Minimum);Equal(high,g.Maximum);
            }
        }
    }
    private static void Pie()
    {
        var g=new PieGeometry(Make(["A","B","C"],[5m,0m,15m]));
        Equal(20m,g.Total);Equal(2,g.Count);Equal(2,g[1].Category);
        Near(.25,g[0].SweepTurn);Near(.25,g[1].StartTurn);Near(.75,g[1].SweepTurn);
        var copy=new PieSlice[2];g.CopySlices(copy);Equal(g[1],copy[1]);
    }
    private static void InvalidPie()
    {
        var unknown=new PieGeometry(Make(["A","B"],[5m,null]));Check(!unknown.IsComplete);Equal<decimal?>(null,unknown.Total);Equal(0,unknown.Count);
        var zero=new PieGeometry(Make(["A","B"],[0m,0m]));Check(zero.IsComplete);Equal(0m,zero.Total);Equal(0,zero.Count);
        var empty=new PieGeometry(Make([],Array.Empty<decimal?>()));Equal(0,empty.Count);
        Throws<ArgumentException>(()=>new CategoryData([],[], "MAD"));
        Throws<ArgumentException>(()=>new PieGeometry(Make(["A"],[-1m])));
        Throws<ArgumentException>(()=>new PieGeometry(Make(["A"],[1m],[2m])));
        Throws<OverflowException>(()=>new PieGeometry(Make(["A","B"],[decimal.MaxValue,.01m])));
    }
    private static void PieTiny()
    {
        var g=new PieGeometry(Make(["A","B"],[0.0000000000000000000000000001m,1m]));
        Check(g[0].SweepTurn>0);Near(1,g[1].SweepTurn);Equal(1.0000000000000000000000000001m,g.Total);
    }
    private static void RandomPie()
    {
        var r=new Random(100);
        for(int i=0;i<1000;i++)
        {
            int n=r.Next(1,30);decimal?[] a=Enumerable.Range(0,n).Select(_=>(decimal?)r.Next(0,1000)/10).ToArray();
            var g=new PieGeometry(Make(Enumerable.Range(0,n).Select(k=>k.ToString()).ToArray(),a));
            decimal total=a.Sum()!.Value;Equal(total,g.Total);decimal prefix=0;int index=0;
            for(int c=0;c<n;c++){decimal v=a[c]!.Value;if(v==0)continue;Equal(c,g[index].Category);Near((double)(prefix/total),g[index].StartTurn);Near((double)(v/total),g[index].SweepTurn);prefix+=v;index++;}
            Equal(index,g.Count);
        }
    }
    private static void Scatter()
    {
        ChartPoint[] src=[new(2,1),new(1,2),new(2,1),new(3,double.NaN),new(9,9)];
        var s=new ScatterSeries(src);src[0]=new(99,99);var b=new PlotPoint[s.Count];
        Equal(3,s.FillVisible(new(0,2,0,2),b));Equal(0,b[0].SourceIndex);Equal(2,b[2].SourceIndex);
        Near(1,b[0].X);Near(.5,b[0].Y);Near(0,b[1].Y);
    }
    private static void InvalidScatter()
    {
        Throws<ArgumentException>(()=>new ScatterSeries([new(double.NaN,1)]));
        Throws<ArgumentException>(()=>new ScatterSeries([new(0,double.PositiveInfinity)]));
        var s=new ScatterSeries([new(0,0)]);
        Throws<ArgumentException>(()=>s.FillVisible(new(0,1,0,1),[]));
        Throws<ArgumentException>(()=>s.FillVisible(new(0,0,0,1),new PlotPoint[1]));
    }
    private static void RandomScatter()
    {
        Random r=new(925);
        for(int i=0;i<1000;i++)
        {
            ChartPoint[] src=Enumerable.Range(0,r.Next(0,250)).Select(_=>new ChartPoint(r.Next(-9,10),r.Next(10)==0?double.NaN:r.Next(-9,10))).ToArray();
            var s=new ScatterSeries(src);var dest=new PlotPoint[src.Length];
            int n=s.FillVisible(new(-4,5,-3,7),dest);
            int[] oracle=Enumerable.Range(0,src.Length).Where(j=>src[j].X>=-4&&src[j].X<=5&&src[j].Y>=-3&&src[j].Y<=7).ToArray();
            Equal(oracle.Length,n);
            for(int j=0;j<n;j++){Equal(oracle[j],dest[j].SourceIndex);Near((src[oracle[j]].X+4)/9,dest[j].X);Near((7-src[oracle[j]].Y)/10,dest[j].Y);}
        }
    }
    private static void Path()
    {
        var a=new AdaptiveSeries([new(0,2),new(1,-20),new(2,30),new(3,4)]);
        var scratch=new EnvelopeColumn[1];var v=new SeriesVertex[4];
        Equal(4,SeriesGeometry.FillPath(a,0,3,scratch,v));
        for(int i=0;i<4;i++){Equal(i,v[i].SourceIndex);Equal(a[i],v[i].Point);Equal(i>0,v[i].ConnectFromPrevious);}
        Throws<ArgumentException>(()=>SeriesGeometry.FillPath(a,0,1,scratch,new SeriesVertex[3]));
    }
    private static void PathMissing()
    {
        var a=new AdaptiveSeries([new(0,1),new(.01,double.NaN),new(.02,2),new(1,3)]);
        var v=new SeriesVertex[8];var s=new EnvelopeColumn[2];
        Equal(3,SeriesGeometry.FillPath(a,0,1,s,v));Check(v.Take(3).All(x=>!x.ConnectFromPrevious));
        var b=new AdaptiveSeries([new(0,1),new(1,double.NaN),new(2,2)]);
        Equal(2,SeriesGeometry.FillPath(b,0,2,new EnvelopeColumn[3],new SeriesVertex[12]));
        var c=new AdaptiveSeries([new(0,1),new(2,2)]);Equal(2,SeriesGeometry.FillPath(c,0,2,s,v));Check(v[1].ConnectFromPrevious);
    }
    private static void RandomPath()
    {
        var r=new Random(520);
        for(int t=0;t<1000;t++)
        {
            int n=r.Next(2,500),columns=r.Next(1,50);
            ChartPoint[] points=Enumerable.Range(0,n).Select(i=>new ChartPoint(i,r.Next(9)==0?double.NaN:r.Next(-50,51))).ToArray();
            var a=new AdaptiveSeries(points);var scratch=new EnvelopeColumn[columns];var v=new SeriesVertex[columns*4];
            int count=SeriesGeometry.FillPath(a,0,n-1,scratch,v);var expected=new List<SeriesVertex>();
            bool connected=false;int pos=0;
            for(int k=0;k<columns;k++)
            {
                int start=pos;double right=(n-1)*((double)(k+1)/columns);
                while(pos<n&&(k==columns-1||points[pos].X<right))pos++;
                if(pos==start)continue;
                int[] indexes=Enumerable.Range(start,pos-start).Where(i=>!double.IsNaN(points[i].Y)).ToArray();
                bool gap=indexes.Length!=pos-start;if(gap)connected=false;
                if(indexes.Length==0)continue;
                int[] selected=[indexes[0],indexes.MinBy(i=>points[i].Y),indexes.MaxBy(i=>points[i].Y),indexes[^1]];
                foreach(int i in selected.Distinct().Order()){expected.Add(new(i,points[i],connected));connected=!gap;}
            }
            Equal(expected.Count,count);Check(expected.SequenceEqual(v.Take(count)));
        }
    }
    private static void SvgBars()
    {
        var data=Make(["<&","B"],[5m,3m],[-3m,null]);
        var svg=XElement.Parse(SvgCharts.RenderBars(new(data,BarLayout.Grouped),"Bars <","Evidence"));
        Equal("img",svg.Attribute("role")!.Value);
        Check(svg.Descendants(Ns+"title").Any(x=>x.Value.Contains("<& · S0: 5 MAD",StringComparison.Ordinal)));
        Check(svg.Descendants(Ns+"title").Any(x=>x.Value.Contains("-3 MAD",StringComparison.Ordinal)));
        Check(svg.Descendants(Ns+"text").Any(x=>x.Value.Contains("Missing values",StringComparison.Ordinal)));
        Check(svg.Descendants(Ns+"text").Any(x=>x.Value=="0"));
        Check(svg.Descendants(Ns+"text").Any(x=>x.Value=="MAD"));
        var stacked=XElement.Parse(SvgCharts.RenderBars(new(data,BarLayout.Stacked),"Stacked","Evidence"));
        Check(!stacked.Descendants(Ns+"title").Any(x=>x.Value.Contains("B · S0",StringComparison.Ordinal)));
    }
    private static void SvgRtl()
    {
        var g=new BarGeometry(Make(["العربية"],[5m]),BarLayout.Grouped);
        var svg=XElement.Parse(SvgCharts.RenderBars(g,"جرد","بيانات",theme:ChartTheme.Dark,rightToLeft:true,palette:["#ABCDEF"]));
        Check(svg.Descendants(Ns+"text").Any(x=>x.Attribute("direction")?.Value=="rtl"));
        Check(svg.Descendants(Ns+"rect").Any(x=>x.Attribute("fill")?.Value=="#ABCDEF"));
        Throws<ArgumentException>(()=>SvgCharts.RenderBars(g,"a","b",palette:["url(x)"]));
    }
    private static void SvgPie()
    {
        var g=new PieGeometry(Make(["A","B"],[1m,3m]));var svg=XElement.Parse(SvgCharts.RenderPie(g,"Pie","Data",innerRadius:.6));
        Equal(2,svg.Descendants(Ns+"path").Count());Check(svg.Descendants(Ns+"text").Any(x=>x.Value=="4"));
        var single=XElement.Parse(SvgCharts.RenderPie(new(Make(["A"],[5m])),"Donut","Data",innerRadius:.6));
        Check(single.Descendants(Ns+"circle").Single().Attribute("stroke-width")!=null);
        var near=XElement.Parse(SvgCharts.RenderPie(new(Make(["A","B"],[1m,0.0000000000000000000000000001m])),"Pie","Data"));
        Equal(2,near.Descendants(Ns+"path").Count());Check(near.Descendants(Ns+"path").First().Attribute("d")!.Value.Count(c=>c=='A')==2);
        Check(SvgCharts.RenderPie(new(Make(["A"],[(decimal?)null])),"Pie","Data").Contains("Incomplete data",StringComparison.Ordinal));
        Check(SvgCharts.RenderPie(new(Make(["A"],[0m])),"Pie","Data").Contains("No positive values",StringComparison.Ordinal));
        Throws<ArgumentOutOfRangeException>(()=>SvgCharts.RenderPie(g,"a","b",innerRadius:1));
    }
    private static void SvgScatter()
    {
        var g=new ScatterSeries([new(1,2),new(9,10),new(2,double.NaN),new(1,2)]);
        var svg=XElement.Parse(SvgCharts.RenderScatter(g,new(0,4,0,4),"Scatter <","Evidence"));
        Equal(2,svg.Descendants(Ns+"circle").Count());
        Equal("Scatter <",svg.Element(Ns+"title")!.Value);
        Check(svg.Descendants(Ns+"title").Any(x=>x.Value.StartsWith("#3:",StringComparison.Ordinal)));
    }
    private static void SvgArea()
    {
        var series=new AdaptiveSeries([new(0,5),new(1,3),new(2,double.NaN),new(3,-4),new(4,9)]);
        var svg=XElement.Parse(SvgCharts.RenderArea(series,0,4,"Area","Gaps"));
        var fill=svg.Descendants(Ns+"path").First();
        Equal(2,fill.Attribute("d")!.Value.Count(ch=>ch=='Z'));Equal(2,fill.Attribute("d")!.Value.Count(ch=>ch=='M'));
        Check(fill.Attribute("fill-opacity")!=null);
        Check(!svg.ToString().Contains("NaN",StringComparison.Ordinal));
    }
    private static void SvgSparkline()
    {
        foreach (ChartPoint[] src in new ChartPoint[][]{[new(0,5)],[new(0,double.MinValue),new(1,double.MaxValue)]})
        {
            string s=SvgCharts.RenderSparkline(new(src),0,1,"Trend","Sample");
            Check(!s.Contains("Infinity",StringComparison.Ordinal)&&!s.Contains("NaN",StringComparison.Ordinal));
            var root=XElement.Parse(s);Equal(0,root.Descendants(Ns+"text").Count());
            Check(root.Descendants(Ns+"path").Any());Equal("Trend",root.Element(Ns+"title")!.Value);
        }
    }
    private static void SvgNoData()
    {
        var empty=new BarGeometry(Make([],Array.Empty<decimal?>()),BarLayout.Grouped);Check(SvgCharts.RenderBars(empty,"A","B").Contains("No data",StringComparison.Ordinal));
        var zero=new BarGeometry(Make(["A"],[0m]),BarLayout.Grouped);Check(SvgCharts.RenderBars(zero,"A","B").Contains("0 MAD",StringComparison.Ordinal));
        var none=new BarGeometry(Make(["A"],[(decimal?)null]),BarLayout.Stacked);Check(SvgCharts.RenderBars(none,"A","B").Contains("Missing values",StringComparison.Ordinal));
    }
}
