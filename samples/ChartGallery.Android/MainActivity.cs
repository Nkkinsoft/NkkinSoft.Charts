using Android.App;
using Android.OS;
using Android.Widget;
using Android.Views;
using Android.Graphics;
using Android.Graphics.Drawables;
using NkkinSoft.Charts;
using NkkinSoft.Charts.Android;

namespace ChartGallery;

[Activity(Label="Nkkin Charts Studio",MainLauncher=true,Exported=true,Icon="@drawable/chart_icon",Theme="@android:style/Theme.Material.Light.NoActionBar")]
public sealed class MainActivity:Activity
{
    private NativeChartView chart=null!;
    private TextView evidence=null!,heading=null!,caption=null!,paletteText=null!;
    private LinearLayout root=null!,card=null!,details=null!;
    private Switch dark=null!,rtl=null!;
    private Spinner types=null!;
    private int palette;
    private static readonly string[][] palettes=[["#087B68","#AD6423","#3566B5","#BD4358"],["#3B82F6","#F59E0B","#0E9F77","#9B59B6"],["#D97757","#377F78","#C6A34C","#7068AB"]];
    private static readonly string[][] darkPalettes=[["#78DEC4","#FFC47D","#9CBFFF","#F8A8B4"],["#93C5FD","#FFE08A","#83E4B9","#D8B4FE"],["#FFBA9F","#A4E3D6","#F4D883","#C7BEFF"]];
    private static readonly string[] paletteNames=["Atlas","Ocean","Terracotta"];

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        var scroll=new ScrollView(this){FillViewport=true};scroll.SetFitsSystemWindows(true);
        root=new LinearLayout(this){Orientation=Orientation.Vertical};
        root.SetPadding(Dp(18),Dp(20),Dp(18),Dp(20));
        heading=Label("Chart Studio",27,true);
        caption=Label("Native Canvas  •  Preview 3  •  Offline",13,false);
        Add(root,heading);Add(root,caption,4);
        types=new Spinner(this);
        var adapter=new ArrayAdapter<string>(this,global::Android.Resource.Layout.SimpleSpinnerItem,GalleryData.Names);
        adapter.SetDropDownViewResource(global::Android.Resource.Layout.SimpleSpinnerDropDownItem);
        types.Adapter=adapter;Add(root,types,14,52);
        var switches=new LinearLayout(this){Orientation=Orientation.Horizontal};switches.SetGravity(GravityFlags.CenterVertical);
        dark=new Switch(this){Text="Dark"};rtl=new Switch(this){Text="RTL"};
        switches.AddView(dark,new LinearLayout.LayoutParams(0,Dp(48),1));switches.AddView(rtl,new LinearLayout.LayoutParams(0,Dp(48),1));
        Add(root,switches,5);
        var paletteRow=new LinearLayout(this){Orientation=Orientation.Horizontal};paletteRow.SetGravity(GravityFlags.CenterVertical);
        paletteText=Label("Palette · Atlas",13,true);
        paletteRow.AddView(paletteText,new LinearLayout.LayoutParams(0,Dp(48),1));
        var paletteButton=new Button(this){Text="Change colors"};paletteButton.SetAllCaps(false);
        paletteRow.AddView(paletteButton,new LinearLayout.LayoutParams(-2,Dp(48)));
        Add(root,paletteRow,4);
        chart=new NativeChartView(this);
        card=new LinearLayout(this){Orientation=Orientation.Vertical};card.SetPadding(Dp(4),Dp(4),Dp(4),Dp(4));
        card.AddView(chart,new LinearLayout.LayoutParams(-1,Dp(330)));Add(root,card,8);
        details=new LinearLayout(this){Orientation=Orientation.Vertical};details.SetPadding(Dp(14),Dp(12),Dp(14),Dp(12));
        Add(details,Label("Selected evidence",14,true));
        evidence=Label("Tap a chart element or choose Next evidence.",14,false);
        evidence.AccessibilityLiveRegion=AccessibilityLiveRegion.Polite;
        Add(details,evidence,6);
        var next=new Button(this){Text="Next evidence"};next.SetAllCaps(false);
        var clear=new Button(this){Text="Clear"};clear.SetAllCaps(false);
        var actions=new LinearLayout(this){Orientation=Orientation.Horizontal};
        actions.AddView(next,new LinearLayout.LayoutParams(0,Dp(48),1));actions.AddView(clear,new LinearLayout.LayoutParams(0,Dp(48),1));
        Add(details,actions,6);Add(root,details,10);
        Add(root,Label("Synthetic data only. No animations, network, database writes or Skia. Tap any visible observation for exact source evidence.",12,false),12);
        scroll.AddView(root);SetContentView(scroll);
        types.ItemSelected+=(_,e)=>{chart.SetChart(GalleryData.Model(e.Position));chart.SetRightToLeft(rtl.Checked||e.Position==8);};
        dark.CheckedChange+=(_,_)=>ApplyAppearance();
        rtl.CheckedChange+=(_,_)=>chart.SetRightToLeft(rtl.Checked||types.SelectedItemPosition==8);
        paletteButton.Click+=(_,_)=>{palette=(palette+1)%palettes.Length;paletteText.Text="Palette · "+paletteNames[palette];ApplyAppearance();};
        next.Click+=(_,_)=>chart.SelectNext();clear.Click+=(_,_)=>chart.ClearSelection();
        chart.SelectionChanged+=(_,e)=>evidence.Text=e.Evidence;
        chart.SetChart(GalleryData.Model(0));ApplyAppearance();
    }

    private void ApplyAppearance()
    {
        bool night=dark.Checked;
        Color bg=Color.ParseColor(night?"#101D1C":"#F3F5F1");
        Color surface=Color.ParseColor(night?"#10201F":"#FFFFFF");
        Color text=Color.ParseColor(night?"#F0F8F3":"#192B2B");
        root.SetBackgroundColor(bg);card.Background=Surface(surface);details.Background=Surface(surface);
        Tint(root,text);
        chart.SetTheme(night?ChartTheme.Dark:ChartTheme.Light,night?darkPalettes[palette]:palettes[palette]);
    }

    private static void Tint(View view,Color color)
    {
        if(view is TextView t&&view is not Button)t.SetTextColor(color);
        if(view is ViewGroup group)for(int i=0;i<group.ChildCount;i++)if(group.GetChildAt(i) is View child)Tint(child,color);
    }
    private GradientDrawable Surface(Color color)
    {var drawable=new GradientDrawable();drawable.SetColor(color);drawable.SetCornerRadius(Dp(18));return drawable;}
    private TextView Label(string text,float sp,bool bold)
    {var v=new TextView(this){Text=text,TextSize=sp};if(bold)v.SetTypeface(Typeface.Default,TypefaceStyle.Bold);return v;}
    private void Add(LinearLayout container,View view,int top=0,int height=-2)
    {var p=new LinearLayout.LayoutParams(-1,height<0?height:Dp(height)){TopMargin=Dp(top)};container.AddView(view,p);}
    private int Dp(float v)=>(int)Math.Round(v*Resources!.DisplayMetrics!.Density);
}
