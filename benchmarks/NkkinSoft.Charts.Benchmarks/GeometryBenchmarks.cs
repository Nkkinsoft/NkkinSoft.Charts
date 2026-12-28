using System.Diagnostics;
using NkkinSoft.Charts;

internal static class GeometryBenchmarks
{
    public static void Run()
    {
        Console.WriteLine("\nPortable geometry kernels (caller-owned buffers, 11 batches × 10 queries):");
        Console.WriteLine("Kernel | Inputs | Output | Median ms/query | B/query");
        const int categories=10_000, seriesCount=4;
        var data=new CategoryData(Enumerable.Range(0,categories).Select(i=>"C"+i).ToArray(),
            Enumerable.Range(0,seriesCount).Select(s=>new CategorySeries("S"+s,"MAD",
                Enumerable.Range(0,categories).Select(i=>(decimal?)((i*(s+3))%300-150)).ToArray())).ToArray(),"MAD");
        foreach(BarLayout layout in Enum.GetValues<BarLayout>())
        {
            var g=new BarGeometry(data,layout);var dest=new BarRectangle[g.Count];
            g.FillRectangles(dest);
            if(dest.Count(x=>x.IsDrawn)!=g.Count)throw new InvalidOperationException("Bar geometry mismatch.");
            Measure("Bar "+layout,g.Count,()=>{g.FillRectangles(dest);return dest.Length;});
        }
        var pie=new PieGeometry(new CategoryData(Enumerable.Range(0,categories).Select(i=>"C"+i).ToArray(),
            [new("Values","MAD",Enumerable.Range(1,categories).Select(i=>(decimal?)i).ToArray())],"MAD"));
        var slices=new PieSlice[pie.Count];pie.CopySlices(slices);
        if(slices.Sum(x=>x.Value)!=pie.Total)throw new InvalidOperationException("Pie source mismatch.");
        Measure("Pie copy",categories,()=>{pie.CopySlices(slices);return slices.Length;});
        const int count=1_000_000;
        ChartPoint[] samples=Enumerable.Range(0,count).Select(i=>new ChartPoint(i,i%107==0?double.NaN:Math.Sin(i*.017)*10)).ToArray();
        var scatter=new ScatterSeries(samples);var p=new PlotPoint[count];var view=new ChartViewport(0,count-1,-10,10);
        int visible=scatter.FillVisible(view,p);
        if(visible!=samples.Count(x=>!double.IsNaN(x.Y)))throw new InvalidOperationException("Scatter visibility mismatch.");
        Measure("Scatter visibility",count,()=>scatter.FillVisible(view,p));
        var adaptive=new AdaptiveSeries(samples);var env=new EnvelopeColumn[1200];var vertices=new SeriesVertex[4800];
        Measure("Adaptive path",count,()=>SeriesGeometry.FillPath(adaptive,0,count-1,env,vertices));
    }

    private static void Measure(string name,int input,Func<int> action)
    {
        int output=0;
        for(int i=0;i<50;i++)output=action();
        var times=new double[11];long bytes=0;
        for(int b=0;b<times.Length;b++)
        {
            long before=GC.GetAllocatedBytesForCurrentThread(), start=Stopwatch.GetTimestamp();
            for(int i=0;i<10;i++)output=action();
            times[b]=Stopwatch.GetElapsedTime(start).TotalMilliseconds/10;
            bytes+=GC.GetAllocatedBytesForCurrentThread()-before;
        }
        Array.Sort(times);
        Console.WriteLine($"{name} | {input:N0} | {output:N0} | {times[5]:F4} | {bytes/110d:F1}");
    }
}
