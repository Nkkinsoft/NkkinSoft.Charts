using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Hosting;
using NkkinSoft.Charts.Android;

namespace NkkinSoft.Charts.Maui;

/// <summary>Android-only MAUI wrapper around the native evidence-aware Canvas chart.</summary>
public sealed class ChartView : View
{
    public static readonly BindableProperty ModelProperty =
        BindableProperty.Create(nameof(Model), typeof(ChartModel), typeof(ChartView), default(ChartModel));
    public static readonly BindableProperty ChartThemeProperty =
        BindableProperty.Create(nameof(ChartTheme), typeof(ChartTheme), typeof(ChartView), global::NkkinSoft.Charts.ChartTheme.Light);
    public static readonly BindableProperty PaletteProperty =
        BindableProperty.Create(nameof(Palette), typeof(IReadOnlyList<string>), typeof(ChartView), default(IReadOnlyList<string>));
    public static readonly BindableProperty RightToLeftProperty =
        BindableProperty.Create(nameof(RightToLeft), typeof(bool), typeof(ChartView), false);

    public ChartModel? Model { get => (ChartModel?)GetValue(ModelProperty); set => SetValue(ModelProperty,value); }
    public ChartTheme ChartTheme { get => (ChartTheme)GetValue(ChartThemeProperty); set => SetValue(ChartThemeProperty,value); }
    public IReadOnlyList<string>? Palette { get => (IReadOnlyList<string>?)GetValue(PaletteProperty); set => SetValue(PaletteProperty,value); }
    public bool RightToLeft { get => (bool)GetValue(RightToLeftProperty); set => SetValue(RightToLeftProperty,value); }
    /// <summary>Currently projected native frame, available after layout; useful for gallery diagnostics.</summary>
    public ChartFrame? ProjectedFrame => (Handler?.PlatformView as NativeChartView)?.Frame;
    public ChartHit? Selection => (Handler?.PlatformView as NativeChartView)?.Selection;
    public event EventHandler<ChartSelectionEventArgs>? SelectionChanged;
    public void SelectNext() => (Handler?.PlatformView as NativeChartView)?.SelectNext();
    public void ClearSelection() => (Handler?.PlatformView as NativeChartView)?.ClearSelection();
    internal void RaiseSelection(ChartSelectionEventArgs args) => SelectionChanged?.Invoke(this,args);
}

public sealed class ChartViewHandler : ViewHandler<ChartView,NativeChartView>
{
    public static readonly IPropertyMapper<ChartView,ChartViewHandler> ChartMapper =
        new PropertyMapper<ChartView,ChartViewHandler>(ViewMapper)
        {
            [nameof(ChartView.Model)] = static (handler,view)=>handler.PlatformView.SetChart(view.Model),
            [nameof(ChartView.ChartTheme)] = static (handler,view)=>handler.PlatformView.SetTheme(view.ChartTheme,view.Palette),
            [nameof(ChartView.Palette)] = static (handler,view)=>handler.PlatformView.SetTheme(view.ChartTheme,view.Palette),
            [nameof(ChartView.RightToLeft)] = static (handler,view)=>handler.PlatformView.SetRightToLeft(view.RightToLeft)
        };

    public ChartViewHandler():base(ChartMapper) { }
    protected override NativeChartView CreatePlatformView()=>new(Context);
    protected override void ConnectHandler(NativeChartView platformView)
    {
        base.ConnectHandler(platformView);
        platformView.SelectionChanged+=OnSelection;
    }
    protected override void DisconnectHandler(NativeChartView platformView)
    {
        platformView.SelectionChanged-=OnSelection;
        platformView.SetChart(null);
        base.DisconnectHandler(platformView);
    }
    private void OnSelection(object? sender,ChartSelectionEventArgs args)=>VirtualView.RaiseSelection(args);
}

public static class ChartAppBuilderExtensions
{
    public static MauiAppBuilder UseNkkinSoftCharts(this MauiAppBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.ConfigureMauiHandlers(handlers=>handlers.AddHandler<ChartView,ChartViewHandler>());
    }
}
