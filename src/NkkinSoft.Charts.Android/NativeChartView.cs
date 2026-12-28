using Android.Content;
using Android.Graphics;
using Android.OS;
using Android.Views;
using GColor = Android.Graphics.Color;
using GPath = Android.Graphics.Path;

namespace NkkinSoft.Charts.Android;

/// <summary>Selection of exact original evidence; null means the last tap selected no chart element.</summary>
public sealed class ChartSelectionEventArgs(ChartHit? hit, string evidence) : EventArgs
{
    public ChartHit? Hit { get; } = hit;
    public string Evidence { get; } = evidence;
}

/// <summary>Static native Canvas chart. All model/size changes must occur on the Android UI thread.
/// No timers, background frame callbacks, Skia or animation engine.</summary>
public sealed class NativeChartView : View
{
    private static readonly Paint.Align AlignLeft = Paint.Align.Left!;
    private static readonly Paint.Align AlignRight = Paint.Align.Right!;
    private static readonly Paint.Align AlignCenter = Paint.Align.Center!;
    private static readonly string[] defaultLight = ["#087B68", "#AD6423", "#3566B5", "#8C4DA3", "#BD4358", "#56783D"];
    private static readonly string[] defaultDark = ["#78DEC4", "#FFC47D", "#9CBFFF", "#E0AEF5", "#F8A8B4", "#BDD88E"];
    private readonly Paint paint = new(PaintFlags.AntiAlias);
    private readonly GPath linePath = new(), areaPath = new();
    private readonly RectF arcRect = new();
    private readonly float density, scaledDensity;
    private readonly int tapSlop;
    private ChartModel? model;
    private ChartFrame? frame;

    private GColor background, foreground, grid, accent;
    private GColor[] colors = [];
    private Label[] labels = [];
    private GridLine[] lines = [];
    private Legend[] legends = [];
    private string visibleTitle = "", visibleSubtitle = "", selectionLabel = "";
    private ChartHit? selection;
    private bool rtl, tap, fromTouch, disposed;
    private float downX, downY;

    public NativeChartView(Context context) : base(context)
    {
        var metrics = context.Resources!.DisplayMetrics!;
        density = metrics.Density;
        scaledDensity = density * (context.Resources!.Configuration!.FontScale);
        tapSlop = ViewConfiguration.Get(context)!.ScaledTouchSlop;
        Clickable = true; Focusable = true;
        ImportantForAccessibility = ImportantForAccessibility.Yes;
        SetWillNotDraw(false);
        SetTheme(ChartTheme.Light);
    }

    public ChartModel? Chart => model;
    public ChartHit? Selection => selection;
    public ChartFrame? Frame => frame;
    public event EventHandler<ChartSelectionEventArgs>? SelectionChanged;

    public void SetChart(ChartModel? chart)
    {
        RequireUi();
        if (ReferenceEquals(model, chart)) return;
        if (chart is ScatterChartModel scatter && scatter.Series.Count > 50_000)
            throw new ArgumentException("Native preview scatter accepts at most 50,000 source points. Filter explicitly before rendering.", nameof(chart));
        if (chart is BarChartModel b && (b.Geometry.Data.CategoryCount > 100 || b.Geometry.Data.SeriesCount > 12))
            throw new ArgumentException("Native preview bars accept at most 100 categories and 12 series.", nameof(chart));
        if (chart is PieChartModel p && p.Geometry.Data.CategoryCount > 16)
            throw new ArgumentException("Native preview pie accepts at most 16 categories.", nameof(chart));
        model = chart;
        selection = null;
        Rebuild();
        NotifySelection();
    }

    public void SetTheme(ChartTheme value, IReadOnlyList<string>? palette = null)
    {
        RequireUi();
        ArgumentNullException.ThrowIfNull(value);
        GColor bg = Parse(value.Background), fg = Parse(value.Foreground), gr = Parse(value.Grid), ac = Parse(value.Accent);
        IReadOnlyList<string> entries = palette ?? (value == ChartTheme.Dark ? defaultDark : defaultLight);
        if (entries.Count is < 1 or > 64) throw new ArgumentException("Palette must have 1–64 colors.", nameof(palette));
        var parsed = new GColor[entries.Count];
        for (int i = 0; i < parsed.Length; i++) parsed[i] = Parse(entries[i]);
        background = bg; foreground = fg; grid = gr; accent = ac; colors = parsed;
        Invalidate();
    }

    public void SetRightToLeft(bool value)
    {
        RequireUi();
        if (rtl == value) return;
        rtl = value;
        selection = null;
        Rebuild();
        NotifySelection();
    }

    /// <summary>Select the next real displayed source item for non-touch users.</summary>
    public void SelectNext()
    {
        RequireUi();
        if (frame is not ChartFrame current || current.EvidenceCount == 0) { SetSelection(null); return; }
        int next = 0;
        if (selection is ChartHit hit)
            for (int i = 0; i < current.EvidenceCount; i++)
                if (current.EvidenceAt(i) == hit) { next = (i + 1) % current.EvidenceCount; break; }
        SetSelection(current.EvidenceAt(next));
    }

    public void ClearSelection() { RequireUi(); SetSelection(null); }

    protected override void OnSizeChanged(int w, int h, int oldw, int oldh)
    {
        base.OnSizeChanged(w, h, oldw, oldh);
        selection = null;
        Rebuild();
        NotifySelection();
    }

    private void Rebuild()
    {
        frame = null; labels = []; lines = []; legends = [];
        linePath.Rewind(); areaPath.Rewind();
        if (model is not ChartModel chart || Width < Dp(90) || Height < Dp(70))
        { ContentDescription = model?.Title ?? "No chart"; Invalidate(); return; }
        bool compact = chart.Kind == ChartKind.Sparkline;
        bool circle = chart is PieChartModel;
        bool horizontal = chart is BarChartModel { Orientation: BarOrientation.Horizontal };
        int legendCount = chart switch
        {
            BarChartModel bar => bar.Geometry.Data.SeriesCount,
            PieChartModel pie => pie.Geometry.Data.CategoryCount,
            _ => 0
        };
        int legendColumns = Math.Max(1, (int)(Width / Dp(110)));
        int legendRows = (legendCount + legendColumns - 1) / legendColumns;
        float left = compact ? Dp(10) : circle ? Dp(16) : horizontal ? Dp(88) : Dp(54);
        float right = Dp(compact ? 10 : 18);
        float top = Dp(compact ? 10 : 55) + (circle ? 0 : legendRows * Sp(15));
        float bottom = Dp(compact ? 10 : 50) + (circle ? legendRows * Sp(15) : 0);
        double pw = Width - left - right, ph = Height - top - bottom;
        if (pw < Dp(24) || ph < Dp(24))
        {
            ContentDescription = chart.Title + ". Plot is too small.";
            Invalidate(); return;
        }
        ChartFrame current = ChartFrame.Create(chart, new(left, top, pw, ph), rtl);
        frame = current;
        visibleTitle = Clip(chart.Title, Width - Dp(30), Sp(17));
        visibleSubtitle = Clip(chart.Description, Width - Dp(30), Sp(11));
        BuildLabels(current, legendRows, legendColumns);
        BuildPaths(current);
        RefreshSelectionText();
        Invalidate();
    }

    private void BuildPaths(ChartFrame current)
    {
        if (current.Model is not TrendChartModel trend) return;
        ReadOnlySpan<ChartFramePoint> points = current.Points;
        bool open = false;
        float priorX = 0;
        foreach (ChartFramePoint p in points)
        {
            float x = (float)p.X, y = (float)p.Y;
            if (!p.ConnectFromPrevious)
            {
                linePath.MoveTo(x, y);
                if (trend.Kind == ChartKind.Area)
                {
                    if (open) { areaPath.LineTo(priorX, (float)current.ZeroPosition); areaPath.Close(); }
                    areaPath.MoveTo(x, (float)current.ZeroPosition); areaPath.LineTo(x, y); open = true;
                }
            }
            else
            {
                linePath.LineTo(x, y);
                if (trend.Kind == ChartKind.Area) areaPath.LineTo(x, y);
            }
            priorX = x;
        }
        if (open) { areaPath.LineTo(priorX, (float)current.ZeroPosition); areaPath.Close(); }
    }

    private void BuildLabels(ChartFrame current, int legendRows, int legendColumns)
    {
        ChartRect p = current.Plot;
        if (current.Model.Kind == ChartKind.Sparkline) return;
        var texts = new List<Label>();
        var gs = new List<GridLine>();
        var ls = new List<Legend>();
        if (current.Model is PieChartModel pie)
        {
            CategoryData data = pie.Geometry.Data;
            for (int c = 0; c < data.CategoryCount; c++)
            {
                float slot = (Width - Dp(32)) / legendColumns;
                float x = Dp(16) + (rtl ? legendColumns - 1 - c % legendColumns : c % legendColumns) * slot;
                float y = (float)p.Bottom + Dp(18) + c / legendColumns * Sp(15);
                string text = data.Category(c) + " " + (data.Value(c, 0)?.ToString("G", System.Globalization.CultureInfo.InvariantCulture) ?? "?");
                ls.Add(new(Clip(text, slot - Dp(20), Sp(11)), x, y, c));
            }
            if (pie.Geometry.Total is decimal total && pie.InnerRadius >= .35)
            {
                texts.Add(new(Clip(total.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    (float)(current.Circle.Width * pie.InnerRadius * .9), Sp(18)),
                    (float)(current.Circle.X + current.Circle.Width / 2),
                    (float)(current.Circle.Y + current.Circle.Height / 2), AlignCenter, Sp(18)));
                texts.Add(new(Clip(data.Unit,(float)(current.Circle.Width * pie.InnerRadius),Sp(10)),
                    (float)(current.Circle.X + current.Circle.Width / 2),
                    (float)(current.Circle.Y + current.Circle.Height / 2) + Sp(14),
                    AlignCenter, Sp(10)));
            }
        }
        else if (current.Model is BarChartModel bar)
        {
            CategoryData data = bar.Geometry.Data;
            bool vertical = bar.Orientation == BarOrientation.Vertical;
            for (int t = 0; t <= 4; t++)
            {
                double ratio = t / 4d;
                if (current.MinimumY == current.MaximumY && t != 2) continue;
                double val = current.MinimumY + (current.MaximumY - current.MinimumY) * ratio;
                if (vertical)
                {
                    float y = (float)(p.Bottom - ratio * p.Height);
                    gs.Add(new((float)p.X, y, (float)p.Right, y, false));
                    texts.Add(new(N(val),(float)p.X-Dp(6),y+Sp(3),AlignRight,Sp(10)));
                }
                else
                {
                    float x = (float)(p.X + ratio * p.Width);
                    gs.Add(new(x,(float)p.Y,x,(float)p.Bottom,false));
                    texts.Add(new(N(val),x,(float)p.Bottom+Sp(13),AlignCenter,Sp(10)));
                }
            }
            if (vertical) gs.Add(new((float)p.X,(float)current.ZeroPosition,(float)p.Right,(float)current.ZeroPosition,true));
            else gs.Add(new((float)current.ZeroPosition,(float)p.Y,(float)current.ZeroPosition,(float)p.Bottom,true));
            if (data.CategoryCount > 0)
            {
                double slot = (vertical ? p.Width : p.Height) / data.CategoryCount;
                int step = Math.Max(1, (int)Math.Ceiling((vertical ? Dp(62) : Sp(14)) / slot));
                for (int c = 0; c < data.CategoryCount; c += step)
                {
                    string label = data.Category(c) + (bar.Geometry.IsIncomplete(c) ? " *" : "");
                    int display = vertical && rtl ? data.CategoryCount - 1 - c : c;
                    if (vertical) texts.Add(new(Clip(label,(float)slot*step-Dp(3),Sp(10)),
                        (float)(p.X+(display+.5)*slot),(float)p.Bottom+Sp(13),AlignCenter,Sp(10)));
                    else texts.Add(new(Clip(label,(float)p.X-Dp(9),Sp(10)),
                        (float)p.X-Dp(6),(float)(p.Y+(display+.5)*slot)+Sp(3),AlignRight,Sp(10)));
                }
            }
            for(int s=0;s<data.SeriesCount;s++)
            {
                float slot=(Width-Dp(32))/legendColumns;
                float x=Dp(16)+(rtl?legendColumns-1-s%legendColumns:s%legendColumns)*slot;
                float y=Dp(48)+s/legendColumns*Sp(15);
                ls.Add(new(Clip(data.SeriesName(s),slot-Dp(20),Sp(11)),x,y,s));
            }
        }
        else
        {
            (double minX,double maxX,string xUnit,string yUnit)=current.Model switch
            {
                TrendChartModel t=>(t.MinX,t.MaxX,t.XUnit,t.YUnit),
                ScatterChartModel s=>(s.Viewport.MinX,s.Viewport.MaxX,s.XUnit,s.YUnit),
                _=>(0,1,"","")
            };
            for(int t=0;t<=4;t++)
            {
                double ratio=t/4d;
                double yv=Interpolate(current.MinimumY,current.MaximumY,ratio);
                double xv=Interpolate(minX,maxX,ratio);
                float y=(float)(p.Bottom-ratio*p.Height),x=(float)(p.X+ratio*p.Width);
                gs.Add(new((float)p.X,y,(float)p.Right,y,false));
                texts.Add(new(N(yv),(float)p.X-Dp(5),y+Sp(3),AlignRight,Sp(10)));
                texts.Add(new(N(xv),x,(float)p.Bottom+Sp(13),t==0?AlignLeft:t==4?AlignRight:AlignCenter,Sp(10)));
            }
            if(yUnit.Length>0)texts.Add(new(Clip(yUnit,Dp(52),Sp(10)),(float)p.X-Dp(5),(float)p.Y-Dp(5),AlignRight,Sp(10)));
            if(xUnit.Length>0)texts.Add(new(Clip(xUnit,Dp(80),Sp(10)),(float)p.Right,(float)p.Bottom+Sp(27),AlignRight,Sp(10)));
        }
        lines=gs.ToArray(); labels=texts.ToArray(); legends=ls.ToArray();
    }

    protected override void OnDraw(Canvas canvas)
    {
        base.OnDraw(canvas);
        canvas.DrawColor(background);
        if (frame is not ChartFrame current)
        {
            Text(canvas,model is null?"No chart":"Chart too small",Width/2f,Height/2f,Sp(13),AlignCenter,foreground);
            return;
        }
        bool compact = current.Model.Kind == ChartKind.Sparkline;
        if (!compact)
        {
            float x = rtl ? Width - Dp(16) : Dp(16);
            Text(canvas, visibleTitle, x, Dp(23), Sp(17), rtl ? AlignRight : AlignLeft, foreground);
            Text(canvas, visibleSubtitle, x, Dp(39), Sp(11), rtl ? AlignRight : AlignLeft, foreground);
        }
        foreach (GridLine l in lines)
        {
            Stroke(l.Baseline ? foreground : grid, Dp(l.Baseline ? 1.1f : .7f));
            canvas.DrawLine(l.X1,l.Y1,l.X2,l.Y2,paint);
        }
        foreach (Label label in labels)
            Text(canvas,label.Value,label.X,label.Y,label.Size,label.Align,foreground);
        foreach (Legend legend in legends)
        {
            Fill(colors[legend.Index % colors.Length]);
            canvas.DrawRoundRect(legend.X,legend.Y-Dp(8),legend.X+Dp(8),legend.Y,Dp(2),Dp(2),paint);
            Text(canvas,legend.Value,legend.X+Dp(12),legend.Y,Sp(11),AlignLeft,foreground);
        }
        if (!current.HasData)
        {
            Text(canvas,current.MissingCount>0?"Incomplete / missing data":"No data",
                (float)(current.Plot.X+current.Plot.Width/2),(float)(current.Plot.Y+current.Plot.Height/2),
                Sp(13),AlignCenter,foreground);
        }
        else if (current.Model is TrendChartModel trend) DrawTrend(canvas,current,trend);
        else if (current.Model is BarChartModel bar) DrawBars(canvas,current,bar);
        else if (current.Model is PieChartModel pie) DrawPie(canvas,current,pie);
        else DrawScatter(canvas,current);

        if (!compact && selectionLabel.Length > 0)
            Text(canvas,selectionLabel,rtl?Width-Dp(16):Dp(16),Height-Dp(10),Sp(11),
                rtl?AlignRight:AlignLeft,foreground);
    }

    private void DrawTrend(Canvas c,ChartFrame current,TrendChartModel model)
    {
        if(model.Kind==ChartKind.Area)
        { Fill(accent); paint.Alpha=52; c.DrawPath(areaPath,paint);paint.Alpha=255; }
        Stroke(accent,Dp(2.1f)); paint.StrokeCap=Paint.Cap.Round; paint.StrokeJoin=Paint.Join.Round;
        c.DrawPath(linePath,paint);
        Fill(accent);
        foreach(ChartFramePoint p in current.Points)
            if(!p.ConnectFromPrevious) c.DrawCircle((float)p.X,(float)p.Y,Dp(2.4f),paint);
        DrawPointSelection(c,current);
    }

    private void DrawScatter(Canvas c,ChartFrame current)
    {
        Fill(accent);paint.Alpha=200;
        foreach(ChartFramePoint p in current.Points)c.DrawCircle((float)p.X,(float)p.Y,Dp(3),paint);
        paint.Alpha=255;DrawPointSelection(c,current);
    }

    private void DrawPointSelection(Canvas c,ChartFrame current)
    {
        if(selection is not ChartHit hit)return;
        foreach(ChartFramePoint p in current.Points)
            if(p.SourceIndex==hit.SourceIndex)
            {
                Fill(background);c.DrawCircle((float)p.X,(float)p.Y,Dp(6),paint);
                Stroke(foreground,Dp(1.8f));c.DrawCircle((float)p.X,(float)p.Y,Dp(6),paint);
                Fill(accent);c.DrawCircle((float)p.X,(float)p.Y,Dp(3),paint);
                break;
            }
    }

    private void DrawBars(Canvas c,ChartFrame current,BarChartModel model)
    {
        foreach(ChartFrameBar b in current.Bars)
        {
            ChartRect r=b.Bounds;
            float x=(float)r.X,y=(float)r.Y,right=(float)r.Right,bottom=(float)r.Bottom;
            GColor color=colors[b.Evidence.Series%colors.Length];
            if(r.Width==0||r.Height==0){Stroke(color,Dp(1.4f));c.DrawLine(x,y,right,bottom,paint);}
            else
            {
                Fill(color);
                if(model.Geometry.Layout==BarLayout.Grouped)
                { float radius=Math.Min(Dp(3),Math.Min(right-x,bottom-y)/2);c.DrawRoundRect(x,y,right,bottom,radius,radius,paint); }
                else c.DrawRect(x,y,right,bottom,paint);
            }
            if(selection is ChartHit hit&&hit.SourceIndex==b.SourceIndex)
            {Stroke(foreground,Dp(2));c.DrawRect(x,y,right,bottom,paint);}
        }
    }

    private void DrawPie(Canvas c,ChartFrame current,PieChartModel model)
    {
        float outer=(float)current.Circle.Width/2,cx=(float)current.Circle.X+outer,cy=(float)current.Circle.Y+outer;
        float inner=outer*(float)model.InnerRadius,center=(outer+inner)/2;
        foreach(PieSlice slice in current.Slices)
        {
            float start=(float)(slice.StartTurn*360-90),sweep=(float)(slice.SweepTurn*360);
            GColor color=colors[slice.Category%colors.Length];
            if(inner==0)
            {
                Fill(color);arcRect.Set(cx-outer,cy-outer,cx+outer,cy+outer);
                if(sweep>=359.999f)c.DrawCircle(cx,cy,outer,paint);else c.DrawArc(arcRect,start,sweep,true,paint);
            }
            else
            {
                Stroke(color,outer-inner);paint.StrokeCap=Paint.Cap.Butt;
                arcRect.Set(cx-center,cy-center,cx+center,cy+center);
                if(sweep>=359.999f)c.DrawCircle(cx,cy,center,paint);else c.DrawArc(arcRect,start,sweep,false,paint);
            }
            if(selection is ChartHit hit&&hit.Category==slice.Category)
            {
                Stroke(foreground,Dp(2));paint.StrokeCap=Paint.Cap.Butt;
                arcRect.Set(cx-outer,cy-outer,cx+outer,cy+outer);
                c.DrawArc(arcRect,start,sweep,false,paint);
            }
        }
    }

    public override bool OnTouchEvent(MotionEvent? e)
    {
        if(e is null)return false;
        switch(e.ActionMasked)
        {
            case MotionEventActions.Down: downX=e.GetX();downY=e.GetY();tap=true;return true;
            case MotionEventActions.Move:
                if(Math.Abs(e.GetX()-downX)>tapSlop||Math.Abs(e.GetY()-downY)>tapSlop)tap=false;
                return true;
            case MotionEventActions.Cancel:tap=false;return true;
            case MotionEventActions.Up:
                if(tap)
                {
                    SetSelection(frame?.HitTest(e.GetX(),e.GetY(),Dp(15)));
                    fromTouch=true;
                    try { PerformClick(); } finally { fromTouch=false; }
                }
                tap=false;return true;
            default:return base.OnTouchEvent(e);
        }
    }

    public override bool PerformClick()
    {
        base.PerformClick();
        if(!fromTouch)SelectNext();
        return true;
    }

    private void SetSelection(ChartHit? hit)
    {
        if(selection==hit)return;
        selection=hit;RefreshSelectionText();Invalidate();NotifySelection();
    }

    private void RefreshSelectionText()
    {
        if(frame is not ChartFrame current){selectionLabel="";return;}
        string evidence=selection is ChartHit hit?current.DescribeHit(hit):"Tap chart or activate to inspect evidence.";
        selectionLabel=Clip(evidence,Width-Dp(30),Sp(11));
        ContentDescription=current.AccessibilitySummary+" "+evidence;
    }

    private void NotifySelection()
    {
        string value=selection is ChartHit hit&&frame is ChartFrame current
            ?current.DescribeHit(hit):"No observation selected";
        SelectionChanged?.Invoke(this,new ChartSelectionEventArgs(selection,value));
    }

    protected override void Dispose(bool disposing)
    {
        if(disposing&&!disposed)
        {
            disposed=true;paint.Dispose();linePath.Dispose();areaPath.Dispose();arcRect.Dispose();
            frame=null;model=null;SelectionChanged=null;
        }
        base.Dispose(disposing);
    }

    private void RequireUi()
    {
        if(disposed)throw new ObjectDisposedException(nameof(NativeChartView));
        if(Looper.MyLooper()?.Equals(Looper.MainLooper)!=true)throw new InvalidOperationException("Update the chart on the Android UI thread.");
    }
    private static GColor Parse(string color)
    {
        if(color is null||color.Length!=7||color[0]!='#'||!color.AsSpan(1).ToString().All(Uri.IsHexDigit))
            throw new ArgumentException("Colors must be #RRGGBB.");
        return GColor.ParseColor(color);
    }
    private float Dp(float value)=>value*density;
    private float Sp(float value)=>value*scaledDensity;
    private static string N(double value)=>value.ToString("G4",System.Globalization.CultureInfo.InvariantCulture);
    private static double Interpolate(double min,double max,double t)=>t==0?min:t==1?max:min*(1-t)+max*t;
    private string Clip(string value,float space,float size)
    {
        if(space<=0)return "";
        paint.TextSize=size;paint.SetStyle(Paint.Style.Fill);
        if(paint.MeasureText(value)<=space)return value;
        int[] indices=System.Globalization.StringInfo.ParseCombiningCharacters(value);
        for(int n=indices.Length-1;n>=0;n--)
        {
            string result=value[..indices[n]]+"…";
            if(paint.MeasureText(result)<=space)return result;
        }
        return "";
    }
    private void Fill(GColor color){paint.SetStyle(Paint.Style.Fill);paint.Color=color;paint.Alpha=255;}
    private void Stroke(GColor color,float width){paint.SetStyle(Paint.Style.Stroke);paint.Color=color;paint.Alpha=255;paint.StrokeWidth=width;}
    private void Text(Canvas canvas,string value,float x,float y,float size,Paint.Align align,GColor color)
    {Fill(color);paint.TextAlign=align;paint.TextSize=size;canvas.DrawText(value,x,y,paint);}
    private readonly record struct Label(string Value,float X,float Y,Paint.Align Align,float Size);
    private readonly record struct GridLine(float X1,float Y1,float X2,float Y2,bool Baseline);
    private readonly record struct Legend(string Value,float X,float Y,int Index);
}
