using Android.App;
using Android.OS;
using Android.Widget;
using Android.Views;
using Android.Graphics;
using Android.Graphics.Drawables;
using NkkinSoft.Charts;
using NkkinSoft.Charts.Android;

namespace ChartGallery;

[Activity(Label="Nkkin Charts Gallery 2",MainLauncher=true,Exported=true,Icon="@drawable/chart_icon",Theme="@android:style/Theme.Material.Light.NoActionBar")]
public sealed class MainActivity:Activity
{
    private readonly GalleryNavigation navigation=new();
    private readonly List<NativeChartView> charts=[];
    private readonly List<LinearLayout> cards=[];
    private readonly List<Button> choices=[];
    private LinearLayout outer=null!,body=null!;
    private ScrollView scroll=null!;
    private TextView position=null!,report=null!;
    private Button previous=null!,next=null!,paletteButton=null!;
    private Switch dark=null!,rtl=null!;
    private int palette;
    private static readonly string[][] palettes=[["#087B68","#AD6423","#3566B5","#BD4358"],["#3B82F6","#F59E0B","#0E9F77","#9B59B6"],["#D97757","#377F78","#C6A34C","#7068AB"]];
    private static readonly string[][] darkPalettes=[["#78DEC4","#FFC47D","#9CBFFF","#F8A8B4"],["#93C5FD","#FFE08A","#83E4B9","#D8B4FE"],["#FFBA9F","#A4E3D6","#F4D883","#C7BEFF"]];
    private static readonly string[] paletteNames=["Atlas","Ocean","Terracotta"];

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        outer=new LinearLayout(this){Orientation=Orientation.Vertical};
        outer.SetPadding(Dp(12),Dp(8),Dp(12),Dp(8));
        outer.SetFitsSystemWindows(true);
        Add(outer,Label("Chart Gallery · 11 examples",21,true));
        Add(outer,Label("All charts are below. Scroll, or use the named buttons.",12,false),2);

        var nav=Row();
        previous=MakeButton("‹ Previous");
        next=MakeButton("Next ›");
        position=Label("",12,true);position.Gravity=GravityFlags.Center;
        nav.AddView(previous,new LinearLayout.LayoutParams(0,Dp(48),1));
        nav.AddView(position,new LinearLayout.LayoutParams(0,Dp(48),1.5f));
        nav.AddView(next,new LinearLayout.LayoutParams(0,Dp(48),1));
        Add(outer,nav);

        var controls=Row();
        dark=new Switch(this){Text="Dark"};rtl=new Switch(this){Text="RTL"};
        paletteButton=MakeButton("Atlas colors");
        var menu=MakeButton("Chart list");
        controls.AddView(dark,new LinearLayout.LayoutParams(0,Dp(48),.8f));
        controls.AddView(rtl,new LinearLayout.LayoutParams(0,Dp(48),.7f));
        controls.AddView(paletteButton,new LinearLayout.LayoutParams(0,Dp(48),1.25f));
        controls.AddView(menu,new LinearLayout.LayoutParams(0,Dp(48),1.1f));
        Add(outer,controls);

        scroll=new ScrollView(this){FillViewport=true};
        body=new LinearLayout(this){Orientation=Orientation.Vertical};
        body.SetPadding(Dp(2),Dp(4),Dp(2),Dp(12));
        Add(body,Label("Choose a chart",16,true),8);
        // Two columns keep visible names and touch targets readable on narrow phones.
        for(int start=0;start<GalleryData.Entries.Count;start+=2)
        {
            var row=Row();
            for(int j=start;j<Math.Min(start+2,GalleryData.Entries.Count);j++)
            {
                int index=j;
                var choice=MakeButton($"{index+1:00} {GalleryData.Entries[index].Name}");
                choice.ContentDescription="Show "+GalleryData.Entries[index].Name;
                choice.Click+=(_,_)=>GoTo(index);
                choices.Add(choice);row.AddView(choice,new LinearLayout.LayoutParams(0,Dp(52),1));
            }
            if(row.ChildCount==1)row.AddView(new View(this),new LinearLayout.LayoutParams(0,Dp(52),1));
            Add(body,row);
        }
        var verify=MakeButton("Verify all 11 chart frames");
        Add(body,verify,6,48);
        report=Label("On-device frame check: tap Verify all 11 chart frames.",12,false);
        report.AccessibilityLiveRegion=AccessibilityLiveRegion.Polite;
        Add(body,report,2);

        for(int j=0;j<GalleryData.Entries.Count;j++)
        {
            int index=j;GalleryEntry item=GalleryData.Entries[index];
            var card=new LinearLayout(this){Orientation=Orientation.Vertical};
            card.SetPadding(Dp(10),Dp(10),Dp(10),Dp(10));
            Add(card,Label($"{index+1:00} · {item.Name}",17,true));
            var chart=new NativeChartView(this);
            chart.SetChart(item.Model);
            chart.SetRightToLeft(item.RequiresRtl);
            charts.Add(chart);cards.Add(card);
            Add(card,chart,4,item.HeightDp);
            var evidence=Label("Tap a chart element to inspect exact evidence.",12,false);
            evidence.AccessibilityLiveRegion=AccessibilityLiveRegion.Polite;
            Add(card,evidence,4);
            chart.SelectionChanged+=(_,e)=>evidence.Text=e.Evidence;
            var actions=Row();
            var evidenceNext=MakeButton("Next evidence");var clear=MakeButton("Clear");
            actions.AddView(evidenceNext,new LinearLayout.LayoutParams(0,Dp(48),1));
            actions.AddView(clear,new LinearLayout.LayoutParams(0,Dp(48),1));
            evidenceNext.Click+=(_,_)=>chart.SelectNext();clear.Click+=(_,_)=>chart.ClearSelection();
            Add(card,actions,2);
            Add(body,card,10);
        }

        Add(body,Label("Synthetic data only. Native Canvas, no animation timers or network calls.",12,false),8);
        scroll.AddView(body);
        outer.AddView(scroll,new LinearLayout.LayoutParams(-1,0,1));
        SetContentView(outer);
        previous.Click+=(_,_)=>{navigation.Move(-1);GoTo(navigation.Index);};
        next.Click+=(_,_)=>{navigation.Move(1);GoTo(navigation.Index);};
        menu.Click+=(_,_)=>scroll.ScrollTo(0,0);
        dark.CheckedChange+=(_,_)=>ApplyAppearance();
        rtl.CheckedChange+=(_,_)=>ApplyRtl();
        paletteButton.Click+=(_,_)=>{palette=(palette+1)%palettes.Length;paletteButton.Text=paletteNames[palette]+" colors";ApplyAppearance();};
        verify.Click+=(_,_)=>report.Text=GalleryDiagnostics.Report(i=>charts[i].Frame);
        scroll.ScrollChange+=(_,_)=>SyncVisible();
        UpdateNavigation();
        ApplyAppearance();
    }

    private void GoTo(int index)
    {
        navigation.Select(index);
        UpdateNavigation();
        scroll.Post(()=>scroll.ScrollTo(0,cards[index].Top));
    }

    private void SyncVisible()
    {
        int y=scroll.ScrollY+Dp(24),index=0;
        for(int i=0;i<cards.Count;i++)if(cards[i].Top<=y)index=i;else break;
        if(body.Height>scroll.Height&&scroll.ScrollY+scroll.Height>=body.Height-Dp(16))index=cards.Count-1;
        if(index!=navigation.Index){navigation.Select(index);UpdateNavigation();}
    }

    private void UpdateNavigation()
    {
        position.Text=$"{navigation.Index+1}/{GalleryData.Entries.Count}\n{navigation.Current.Name}";
        previous.Enabled=navigation.CanPrevious;next.Enabled=navigation.CanNext;
        for(int i=0;i<choices.Count;i++)
        {
            choices[i].Selected=i==navigation.Index;
            choices[i].Alpha=i==navigation.Index?1f:.82f;
        }
    }

    private void ApplyRtl()
    {
        for(int i=0;i<charts.Count;i++)charts[i].SetRightToLeft(rtl.Checked||GalleryData.Entries[i].RequiresRtl);
    }

    private void ApplyAppearance()
    {
        bool night=dark.Checked;
        Color bg=Color.ParseColor(night?"#101D1C":"#F3F5F1");
        Color surface=Color.ParseColor(night?"#10201F":"#FFFFFF");
        Color text=Color.ParseColor(night?"#F0F8F3":"#192B2B");
        outer.SetBackgroundColor(bg);Tint(outer,text);
        for(int i=0;i<charts.Count;i++)
        {
            cards[i].Background=Surface(surface);
            charts[i].SetTheme(night?ChartTheme.Dark:ChartTheme.Light,night?darkPalettes[palette]:palettes[palette]);
        }
    }

    private static void Tint(View view,Color color)
    {
        if(view is TextView t&&view is not Button)t.SetTextColor(color);
        if(view is ViewGroup group)for(int i=0;i<group.ChildCount;i++)if(group.GetChildAt(i) is View child)Tint(child,color);
    }
    private GradientDrawable Surface(Color color)
    {var drawable=new GradientDrawable();drawable.SetColor(color);drawable.SetCornerRadius(Dp(15));return drawable;}
    private TextView Label(string text,float sp,bool bold)
    {var v=new TextView(this){Text=text,TextSize=sp};if(bold)v.SetTypeface(Typeface.Default,TypefaceStyle.Bold);return v;}
    private Button MakeButton(string text)
    {var b=new Button(this){Text=text,TextSize=12};b.SetAllCaps(false);return b;}
    private LinearLayout Row()
    {var row=new LinearLayout(this){Orientation=Orientation.Horizontal};row.SetGravity(GravityFlags.CenterVertical);return row;}
    private void Add(LinearLayout container,View view,int top=0,int height=-2)
    {var p=new LinearLayout.LayoutParams(-1,height<0?height:Dp(height)){TopMargin=Dp(top)};container.AddView(view,p);}
    private int Dp(float v)=>(int)Math.Round(v*Resources!.DisplayMetrics!.Density);
}
