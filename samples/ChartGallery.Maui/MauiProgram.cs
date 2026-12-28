using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Hosting;
using NkkinSoft.Charts;
using NkkinSoft.Charts.Maui;
using ChartGallery;

namespace ChartGalleryMaui;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()=>MauiApp.CreateBuilder().UseMauiApp<App>().UseNkkinSoftCharts().Build();
}

public sealed class App:Application
{
    protected override Window CreateWindow(IActivationState? activationState)=>new(new GalleryPage());
}

public sealed class GalleryPage:ContentPage
{
    private readonly GalleryNavigation navigation=new();
    private readonly List<ChartView> charts=[];
    private readonly List<Border> cards=[];
    private readonly List<Button> choices=[];
    private readonly List<Label> labels=[];
    private readonly VerticalStackLayout body=new(){Spacing=10,Padding=new Thickness(2,4,2,12)};
    private readonly ScrollView scroll;
    private readonly Label position;
    private readonly Label report;
    private readonly Button previous;
    private readonly Button next;
    private readonly Switch dark=new();
    private readonly Switch rtl=new();
    private readonly Button paletteButton;
    private int palette;
    private static readonly string[][] palettes=[["#087B68","#AD6423","#3566B5","#BD4358"],["#3B82F6","#F59E0B","#0E9F77","#9B59B6"],["#D97757","#377F78","#C6A34C","#7068AB"]];
    private static readonly string[][] darkPalettes=[["#78DEC4","#FFC47D","#9CBFFF","#F8A8B4"],["#93C5FD","#FFE08A","#83E4B9","#D8B4FE"],["#FFBA9F","#A4E3D6","#F4D883","#C7BEFF"]];
    private static readonly string[] paletteNames=["Atlas","Ocean","Terracotta"];

    public GalleryPage()
    {
        Title="Nkkin Charts · MAUI Gallery 2";
        SafeAreaEdges=Microsoft.Maui.SafeAreaEdges.Container;
        var heading=Text("Chart Gallery · 11 examples",21,true);
        var caption=Text("All chart types below. Scroll or tap named buttons.",12);
        position=Text("",12,true);position.HorizontalTextAlignment=TextAlignment.Center;position.VerticalTextAlignment=TextAlignment.Center;
        previous=Action("‹ Previous");next=Action("Next ›");
        var nav=Columns(1,1.5,1);nav.Add(previous,0);nav.Add(position,1);nav.Add(next,2);
        paletteButton=Action("Atlas colors");var menu=Action("Chart list");
        var controls=Columns(1,1,1.35,1.15);
        controls.Add(new VerticalStackLayout{Children={Text("Dark",11),dark}},0);
        controls.Add(new VerticalStackLayout{Children={Text("RTL",11),rtl}},1);
        controls.Add(paletteButton,2);controls.Add(menu,3);
        var header=new VerticalStackLayout{Spacing=3,Children={heading,caption,nav,controls}};
        body.Children.Add(Text("Choose a chart",16,true));

        for(int start=0;start<GalleryData.Entries.Count;start+=2)
        {
            var row=Columns(1,1);
            for(int j=start;j<Math.Min(start+2,GalleryData.Entries.Count);j++)
            {
                int index=j;var choice=Action($"{index+1:00} {GalleryData.Entries[index].Name}");
                SemanticProperties.SetDescription(choice,"Show "+GalleryData.Entries[index].Name);
                choice.Clicked+=async (_,_)=>await GoTo(index);
                choices.Add(choice);row.Add(choice,index-start);
            }
            body.Children.Add(row);
        }
        var verify=Action("Verify all 11 chart frames");
        body.Children.Add(verify);
        report=Text("On-device frame check: tap Verify all 11 chart frames.",12);
        body.Children.Add(report);

        for(int index=0;index<GalleryData.Entries.Count;index++)
        {
            GalleryEntry item=GalleryData.Entries[index];
            var chart=new ChartView { Model=item.Model,RightToLeft=item.RequiresRtl,HeightRequest=item.HeightDp };
            var evidence=Text("Tap a chart element to inspect exact evidence.",12);
            chart.SelectionChanged+=(_,e)=>evidence.Text=e.Evidence;
            var evidenceNext=Action("Next evidence");var clear=Action("Clear");
            evidenceNext.Clicked+=(_,_)=>chart.SelectNext();clear.Clicked+=(_,_)=>chart.ClearSelection();
            var actions=Columns(1,1);actions.Add(evidenceNext,0);actions.Add(clear,1);
            var card=new Border
            {
                StrokeThickness=0,StrokeShape=new RoundRectangle{CornerRadius=14},
                Padding=10,Content=new VerticalStackLayout{Spacing=4,Children=
                {
                    Text($"{index+1:00} · {item.Name}",17,true),chart,evidence,actions
                }}
            };
            charts.Add(chart);cards.Add(card);body.Children.Add(card);
        }
        body.Children.Add(Text("Synthetic data only. Each card is a real native chart control; no animation timers or network calls.",12));
        scroll=new ScrollView{Content=body};
        var root=new Grid{Padding=new Thickness(12,8),RowSpacing=4};
        root.RowDefinitions.Add(new RowDefinition(GridLength.Auto));root.RowDefinitions.Add(new RowDefinition(GridLength.Star));
        root.Add(header,0,0);root.Add(scroll,0,1);
        Content=root;
        previous.Clicked+=async (_,_)=>{navigation.Move(-1);await GoTo(navigation.Index);};
        next.Clicked+=async (_,_)=>{navigation.Move(1);await GoTo(navigation.Index);};
        menu.Clicked+=async (_,_)=>await scroll.ScrollToAsync(0,0,false);
        dark.Toggled+=(_,_)=>ApplyAppearance();
        rtl.Toggled+=(_,_)=>ApplyRtl();
        paletteButton.Clicked+=(_,_)=>{palette=(palette+1)%palettes.Length;paletteButton.Text=paletteNames[palette]+" colors";ApplyAppearance();};
        verify.Clicked+=(_,_)=>report.Text=GalleryDiagnostics.Report(i=>charts[i].ProjectedFrame);
        scroll.Scrolled+=(_,e)=>SyncVisible(e.ScrollY);
        UpdateNavigation();
        ApplyAppearance();
    }

    private async Task GoTo(int index)
    {
        navigation.Select(index);UpdateNavigation();
        await scroll.ScrollToAsync(cards[index],ScrollToPosition.Start,false);
    }

    private void SyncVisible(double scrollY)
    {
        double y=scrollY+24;int index=0;
        for(int i=0;i<cards.Count;i++)if(cards[i].Y<=y)index=i;else break;
        if(body.Height>scroll.Height&&scrollY+scroll.Height>=body.Height-16)index=cards.Count-1;
        if(index!=navigation.Index){navigation.Select(index);UpdateNavigation();}
    }

    private void UpdateNavigation()
    {
        position.Text=$"{navigation.Index+1}/{GalleryData.Entries.Count}\n{navigation.Current.Name}";
        previous.IsEnabled=navigation.CanPrevious;next.IsEnabled=navigation.CanNext;
        for(int i=0;i<choices.Count;i++)choices[i].Opacity=i==navigation.Index?1:.82;
    }

    private void ApplyRtl()
    {
        for(int i=0;i<charts.Count;i++)charts[i].RightToLeft=rtl.IsToggled||GalleryData.Entries[i].RequiresRtl;
    }

    private void ApplyAppearance()
    {
        bool night=dark.IsToggled;
        Color bg=Color.FromArgb(night?"#101D1C":"#F3F5F1");
        Color surface=Color.FromArgb(night?"#10201F":"#FFFFFF");
        Color text=Color.FromArgb(night?"#F0F8F3":"#192B2B");
        BackgroundColor=bg;
        foreach(Label label in labels)label.TextColor=text;
        for(int i=0;i<charts.Count;i++)
        {
            cards[i].BackgroundColor=surface;
            charts[i].ChartTheme=night?ChartTheme.Dark:ChartTheme.Light;
            charts[i].Palette=night?darkPalettes[palette]:palettes[palette];
        }
    }

    private Label Text(string value,double size,bool bold=false)
    {
        var label=new Label{Text=value,FontSize=size,FontAttributes=bold?FontAttributes.Bold:FontAttributes.None};
        labels.Add(label);return label;
    }

    private static Button Action(string text)=>new(){Text=text,FontSize=12,MinimumHeightRequest=48,Padding=new Thickness(4,2)};
    private static Grid Columns(params double[] weights)
    {
        var grid=new Grid{ColumnSpacing=4};
        foreach(double weight in weights)grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(weight,GridUnitType.Star)));
        return grid;
    }
}
