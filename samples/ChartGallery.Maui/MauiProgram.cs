using Microsoft.Maui;
using Microsoft.Maui.Controls;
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
    public GalleryPage()
    {
        Title="Nkkin Charts · MAUI";
        var chart=new ChartView{Model=GalleryData.Model(0),HeightRequest=330};
        var type=new Picker{Title="Chart type",ItemsSource=GalleryData.Names,SelectedIndex=0};
        var details=new Label{Text="Tap an observation for exact evidence.",FontSize=15};
        var dark=new Switch();var rtl=new Switch();
        var next=new Button{Text="Next evidence"};var clear=new Button{Text="Clear"};
        chart.SelectionChanged+=(_,e)=>details.Text=e.Evidence;
        type.SelectedIndexChanged+=(_,_)=>{if(type.SelectedIndex>=0){chart.Model=GalleryData.Model(type.SelectedIndex);chart.RightToLeft=rtl.IsToggled||type.SelectedIndex==8;}};
        dark.Toggled+=(_,e)=>chart.ChartTheme=e.Value?ChartTheme.Dark:ChartTheme.Light;
        rtl.Toggled+=(_,e)=>chart.RightToLeft=e.Value||type.SelectedIndex==8;
        next.Clicked+=(_,_)=>chart.SelectNext();clear.Clicked+=(_,_)=>chart.ClearSelection();
        Content=new ScrollView{Content=new VerticalStackLayout
        {
            Padding=18,Spacing=12,Children=
            {
                new Label{Text="Chart Studio",FontSize=26,FontAttributes=FontAttributes.Bold},
                new Label{Text="Native Android view through the MAUI handler"},
                type,new HorizontalStackLayout{Spacing=16,Children={new Label{Text="Dark"},dark,new Label{Text="RTL"},rtl}},
                chart,new Label{Text="Selected evidence",FontAttributes=FontAttributes.Bold},details,
                new HorizontalStackLayout{Spacing=10,Children={next,clear}}
            }
        }};
    }
}
