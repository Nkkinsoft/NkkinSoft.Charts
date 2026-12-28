using ChartGallery;
using NkkinSoft.Charts;

internal static class GalleryNavigationTests
{
    public static (string Name,Action Run)[] Cases =>
    [
        ("gallery named selector exposes all 11 actual variants", Catalog),
        ("gallery next/previous and direct selection use actual model", Select),
        ("gallery all frames preserve model identity and geometry on narrow phone", Narrow),
        ("gallery frame diagnostic catches line fallback and same-kind wrong model", DetectWrongFrame),
        ("gallery diagnostic detects missing model layout and forced RTL", DetectLayout),
        ("gallery visible evidence can be selected for every chart type", Evidence)
    ];

    private static readonly ChartKind[] Kinds=
        [ChartKind.Line,ChartKind.Area,ChartKind.Bars,ChartKind.Bars,ChartKind.Bars,ChartKind.Bars,
         ChartKind.Donut,ChartKind.Pie,ChartKind.Scatter,ChartKind.Sparkline,ChartKind.Bars];
    private static void Check(bool condition) { if(!condition)throw new InvalidOperationException("Condition failed."); }
    private static void Equal<T>(T expected,T actual) { if(!EqualityComparer<T>.Default.Equals(expected,actual))throw new InvalidOperationException($"Expected {expected}, got {actual}."); }
    private static void Throws<T>(Action action) where T:Exception { try{action();}catch(T){return;}throw new InvalidOperationException($"Expected {typeof(T).Name}."); }

    private static void Catalog()
    {
        Equal(11,GalleryData.Entries.Count);
        Equal(11,GalleryData.Entries.Select(e=>e.Name).Distinct(StringComparer.Ordinal).Count());
        for(int i=0;i<Kinds.Length;i++)Equal(Kinds[i],GalleryData.Entries[i].Model.Kind);
        for(int i=2;i<=5;i++)
        {
            var model=(BarChartModel)GalleryData.Entries[i].Model;
            Equal(i<4?BarLayout.Grouped:BarLayout.Stacked,model.Geometry.Layout);
            Equal(i%2==0?BarOrientation.Vertical:BarOrientation.Horizontal,model.Orientation);
        }
        Check(((PieChartModel)GalleryData.Entries[6].Model).InnerRadius>0);
        Equal(0d,((PieChartModel)GalleryData.Entries[7].Model).InnerRadius);
        Check(GalleryData.Entries[10].RequiresRtl);
    }

    private static void Select()
    {
        var navigation=new GalleryNavigation();
        Equal(0,navigation.Index);Check(!navigation.CanPrevious&&navigation.CanNext);
        for(int i=0;i<11;i++)
        {
            GalleryEntry entry=navigation.Select(i);
            Check(ReferenceEquals(entry.Model,GalleryData.Entries[i].Model));
            Equal(Kinds[i],navigation.Current.Model.Kind);
            Equal(i,navigation.Index);
        }
        Check(navigation.CanPrevious&&!navigation.CanNext);
        Equal(10,navigation.Move(int.MaxValue).Model==GalleryData.Entries[10].Model?navigation.Index:-1);
        Equal(0,navigation.Move(int.MinValue).Model==GalleryData.Entries[0].Model?navigation.Index:-1);
        for(int i=0;i<10;i++){navigation.Move(1);Equal(i+1,navigation.Index);}
        for(int i=10;i>0;i--){navigation.Move(-1);Equal(i-1,navigation.Index);}
        Throws<ArgumentOutOfRangeException>(()=>navigation.Select(-1));
        Throws<ArgumentOutOfRangeException>(()=>navigation.Select(11));
    }

    private static ChartFrame[] Frames(double width)
    {
        var nav=new GalleryNavigation();
        var result=new ChartFrame[GalleryData.Entries.Count];
        for(int i=0;i<result.Length;i++)
        {
            GalleryEntry entry=nav.Select(i);
            // A conservative plot after native margins on a narrow phone.
            // This is a portable frame test, not an Android layout screenshot.
            bool compact=entry.Model.Kind==ChartKind.Sparkline;
            bool horizontal=entry.Model is BarChartModel { Orientation:BarOrientation.Horizontal };
            double left=compact?10:horizontal?88:54,right=compact?10:18;
            double height=compact?entry.HeightDp-20:entry.HeightDp-130;
            result[i]=ChartFrame.Create(entry.Model,new(left,55,width-left-right,height),entry.RequiresRtl);
        }
        return result;
    }

    private static void Narrow()
    {
        foreach(double viewWidth in new[]{220d,280d,320d})
        {
            ChartFrame[] frames=Frames(viewWidth);
            GalleryFrameCheck[] checks=GalleryDiagnostics.Check(i=>frames[i]);
            Equal(11,checks.Count(c=>c.Passed));
            for(int i=0;i<frames.Length;i++)
            {
                Check(ReferenceEquals(frames[i].Model,GalleryData.Entries[i].Model));
                Equal(Kinds[i],frames[i].Model.Kind);
                Check(frames[i].EvidenceCount>0);
                foreach(var point in frames[i].Points)
                    Check(frames[i].Plot.Contains(point.X,point.Y));
                foreach(var bar in frames[i].Bars)
                    Check(bar.Bounds.Width>=0&&bar.Bounds.Height>=0);
            }
        }
    }

    private static void DetectWrongFrame()
    {
        ChartFrame[] frames=Frames(280);
        frames[1]=frames[0]; // line accidentally rendered instead of area
        frames[3]=frames[2]; // same kind Bars, but wrong model and orientation
        GalleryFrameCheck[] checks=GalleryDiagnostics.Check(i=>frames[i]);
        Check(!checks[1].Passed&&!checks[3].Passed);
        Equal(9,checks.Count(c=>c.Passed));
        Check(GalleryDiagnostics.Report(i=>frames[i]).StartsWith("9/11",StringComparison.Ordinal));
    }

    private static void DetectLayout()
    {
        ChartFrame[] frames=Frames(280);
        frames[10]=ChartFrame.Create(GalleryData.Entries[10].Model,frames[10].Plot,false);
        GalleryFrameCheck[] checks=GalleryDiagnostics.Check(i=>i==4?null:frames[i]);
        Equal(9,checks.Count(c=>c.Passed));
        Check(checks[4].Detail.Contains("No frame yet",StringComparison.Ordinal));
        Check(!checks[10].Passed);
    }

    private static void Evidence()
    {
        foreach(ChartFrame frame in Frames(220))
        {
            var hit=frame.EvidenceAt(0);
            Equal(frame.Model.Kind,hit.Kind);
            Check(frame.DescribeHit(hit).Length>0);
            if(frame.Points.Length>0)
            {
                var point=frame.Points[0];
                Equal(hit,frame.HitTest(point.X,point.Y,0)!.Value);
            }
            else if(frame.Bars.Length>0)
            {
                var bar=frame.Bars[0];
                Equal(hit,frame.HitTest(bar.Bounds.X+bar.Bounds.Width/2,bar.Bounds.Y+bar.Bounds.Height/2,0)!.Value);
            }
            else
            {
                var slice=frame.Slices[0];
                double angle=(slice.StartTurn+slice.SweepTurn/2)*Math.Tau-Math.PI/2;
                double r=frame.Circle.Width*.4;
                double x=frame.Circle.X+frame.Circle.Width/2+r*Math.Cos(angle);
                double y=frame.Circle.Y+frame.Circle.Height/2+r*Math.Sin(angle);
                Equal(hit,frame.HitTest(x,y)!.Value);
            }
        }
    }
}
