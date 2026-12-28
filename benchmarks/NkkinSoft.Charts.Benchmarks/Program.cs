using System.Diagnostics;
using System.Runtime.InteropServices;
using NkkinSoft.Charts;

const int width=1200, batches=11, iterations=10;
Console.WriteLine($"Runtime: {RuntimeInformation.FrameworkDescription}; {RuntimeInformation.OSDescription}; {RuntimeInformation.ProcessArchitecture}");
Console.WriteLine($"Viewport {width} columns; {batches} alternating batches × {iterations} queries; exact equality verified for every column.");
Console.WriteLine("Samples | Build ms | Build bytes | Scan median ms/query | Adaptive median ms/query | Scan B/query | Adaptive B/query | Speedup");
foreach(int n in new[]{10_000,100_000,1_000_000})
{
    var data=new ChartPoint[n];
    for(int i=0;i<n;i++) data[i]=new(i, i%104729==0?2000:i%65537==0?-1000:i%107==0?double.NaN:Math.Sin(i*.017)*20+i%11);
    if(n==10_000) _=new AdaptiveSeries(data); // warm constructor before measuring build
    long allocationStart=GC.GetAllocatedBytesForCurrentThread();
    long buildStart=Stopwatch.GetTimestamp();
    var series=new AdaptiveSeries(data);
    double build=Stopwatch.GetElapsedTime(buildStart).TotalMilliseconds;
    long buildBytes=GC.GetAllocatedBytesForCurrentThread()-allocationStart;
    var scan=new EnvelopeColumn[width];var indexed=new EnvelopeColumn[width];
    for(int query=0;query<10;query++)
    {
        double lo=query*(n*.015),hi=n-1-query*(n*.009);
        Scan(data,lo,hi,scan);series.FillEnvelope(lo,hi,indexed);
        if(!scan.AsSpan().SequenceEqual(indexed)) throw new InvalidOperationException("Exact parity failed.");
    }
    // Warm both paths and query variation before measurement.
    for(int warm=0;warm<50;warm++){double lo=warm%10*(n*.015),hi=n-1-warm%10*(n*.009); Scan(data,lo,hi,scan);series.FillEnvelope(lo,hi,indexed);}
    var sTimes=new double[batches];var iTimes=new double[batches];long sBytes=0,iBytes=0;
    for(int batch=0;batch<batches;batch++)
    {
        if(batch%2==0){Measure(false,batch);Measure(true,batch);}
        else{Measure(true,batch);Measure(false,batch);}
    }
    Array.Sort(sTimes);Array.Sort(iTimes);
    double sm=sTimes[batches/2],im=iTimes[batches/2];
    Console.WriteLine($"{n:N0} | {build:F3} | {buildBytes:N0} | {sm:F4} | {im:F4} | {(double)sBytes/(batches*iterations):F1} | {(double)iBytes/(batches*iterations):F1} | {sm/im:F2}x");
    // Observable result after timed loops; no per-query allocation for either implementation.
    GC.KeepAlive(scan);GC.KeepAlive(indexed);
    void Measure(bool useIndex,int batch)
    {
        long before=GC.GetAllocatedBytesForCurrentThread();long begin=Stopwatch.GetTimestamp();
        for(int iteration=0;iteration<iterations;iteration++)
        {
            double lo=iteration*(n*.015),hi=n-1-iteration*(n*.009);
            if(useIndex)series.FillEnvelope(lo,hi,indexed);else Scan(data,lo,hi,scan);
        }
        double elapsed=Stopwatch.GetElapsedTime(begin).TotalMilliseconds/iterations;
        long bytes=GC.GetAllocatedBytesForCurrentThread()-before;
        if(useIndex){iTimes[batch]=elapsed;iBytes+=bytes;}else{sTimes[batch]=elapsed;sBytes+=bytes;}
    }
}

GeometryBenchmarks.Run();

static void Scan(ChartPoint[] p,double lo,double hi,Span<EnvelopeColumn> dest)
{
    int l=0,r=p.Length;
    while(l<r){int m=l+((r-l)>>1);if(p[m].X<lo)l=m+1;else r=m;}
    int pos=l;
    for(int k=0;k<dest.Length;k++)
    {
        int start=pos,first=-1,min=-1,max=-1,last=-1,missing=0;
        double right=Math.Clamp(lo+(hi-lo)*((double)(k+1)/dest.Length),lo,hi);
        while(pos<p.Length&&(k==dest.Length-1?p[pos].X<=hi:p[pos].X<right))
        {
            int i=pos++;double y=p[i].Y;
            if(double.IsNaN(y)){missing++;continue;}
            if(first<0){first=min=max=i;}
            else{if(y<p[min].Y)min=i;if(y>p[max].Y)max=i;}
            last=i;
        }
        dest[k]=new(start,pos,first,min,max,last,missing);
    }
}
