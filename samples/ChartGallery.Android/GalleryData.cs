using NkkinSoft.Charts;

namespace ChartGallery;

internal static class GalleryData
{
    public static readonly string[] Names=["Line · receiving cost","Area · receiving cost","Grouped columns","Diverging stacked bars","Donut · stock health","Pie · inventory value","Scatter · quantity/value","Sparkline","Arabic stock columns"];
    public static ChartModel Model(int index)
    {
        ChartPoint[] points=[new(0,110),new(1,180),new(2,140),new(3,360),new(4,260),new(5,double.NaN),new(6,420),new(7,290),new(8,480),new(9,320)];
        var series=new AdaptiveSeries(points);
        CategoryData movement=new(["Dairy","Pantry","Household","Hardware"],[
            new("Received","MAD",[540m,420m,150m,260m]),new("Removed","MAD",[-240m,-180m,-70m,-100m])],"MAD");
        CategoryData health=new(["Healthy","Low stock","Out of stock"],[new("Products","products",[149m,23m,8m])],"products");
        return index switch
        {
            0=>new TrendChartModel("Receiving cost","Synthetic 10-day trend · missing day stays a gap",series,0,9,ChartKind.Line,"day","MAD"),
            1=>new TrendChartModel("Receiving cost","Area uses a zero baseline; no fabricated missing data",series,0,9,ChartKind.Area,"day","MAD"),
            2=>new BarChartModel("Inventory movements","Incoming and outgoing value · MAD",new(movement,BarLayout.Grouped)),
            3=>new BarChartModel("Movement composition","Signed stock changes · MAD",new(movement,BarLayout.Stacked),BarOrientation.Horizontal),
            4=>new PieChartModel("Stock health","180 synthetic products · dashboard",new(health),.6),
            5=>new PieChartModel("Inventory value","Synthetic purchase-cost totals in MAD",new(new CategoryData(["Dairy","Pantry","Household","Hardware"],[new("Value","MAD",[540m,420m,150m,260m])],"MAD"))),
            6=>new ScatterChartModel("Quantity vs purchase value","Each point represents one synthetic product",new ScatterSeries([new(10,95),new(22,165),new(25,180),new(39,220),new(42,250),new(48,290),new(55,350),new(21,320)]),new(0,60,0,400),"pieces","MAD"),
            7=>new TrendChartModel("Receiving trend","Compact peak-preserving trend",series,0,9,ChartKind.Sparkline),
            _=>new BarChartModel("حركة المخزون","بيانات توضيحية بالدرهم",new(new CategoryData(["الألبان","البقالة","المنزل","الأدوات"],[new("الوارد","درهم",[540m,420m,150m,260m]),new("الصادر","درهم",[-240m,-180m,-70m,-100m])],"درهم"),BarLayout.Grouped))
        };
    }
}
