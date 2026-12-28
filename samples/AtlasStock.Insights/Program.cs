using NkkinSoft.Charts;

// Synthetic, same-unit observations. No real inventory or database writes.
DateTimeOffset day=new(2026,12,1,0,0,0,TimeSpan.Zero);
Observation[] events=[
    new("receipt-001","Dairy",day,"MAD",320m),
    new("receipt-002","Hardware",day.AddDays(1),"MAD",180m),
    new("receipt-003","Dairy",day.AddDays(7),"MAD",540m),
    new("receipt-004","Hardware",day.AddDays(9),"MAD",260m),
    new("receipt-005","Household",day.AddDays(10),"MAD",150m)
];
var report=ChartIntelligence.Compare(events,new(day,day.AddDays(7)),new(day.AddDays(7),day.AddDays(14)),"MAD",completeEventLog:true);
Console.WriteLine($"Receiving cost change: {report.Previous.Total} → {report.Current.Total} MAD; Δ {report.Delta} MAD.");
foreach (var item in report.Groups)
    Console.WriteLine($"{item.Group}: Δ {item.Delta} MAD; evidence: {string.Join(", ",item.CurrentEvidence.Select(e=>e.Id))}");
var whatIf=report.Simulate("Dairy", -40m,"MAD");
Console.WriteLine($"Hypothetical Dairy receiving cost reduction: {whatIf.ProjectedTotal} MAD (original {whatIf.OriginalTotal} MAD; unchanged).");
var points=Enumerable.Range(0,14).Select(i=>new ChartPoint(i,(double)events.Where(e=>e.Time==day.AddDays(i)).Sum(e=>e.Value??0))).ToArray();
string directory=args.Length>0?args[0]:"artifacts";
Directory.CreateDirectory(directory);
string path=Path.Combine(directory,"atlas-stock-receiving.svg");
File.WriteAllText(path,SvgLineChart.Render(new AdaptiveSeries(points),0,13,"Receiving cost • 14 days","Synthetic daily receiving costs in Moroccan dirhams. Not sales or profit.",900,420,ChartTheme.Light,
    xLabel:x=>day.AddDays(x).ToString("dd MMM"),yLabel:y=>$"{y:N0} DH"));
Console.WriteLine($"Rendered SVG: {path}");

// Portable chart gallery — synthetic data, no DB or application changes.
void Save(string name,string svg)
{
    string file=Path.Combine(directory,name+".svg");File.WriteAllText(file,svg);Console.WriteLine("Rendered SVG: "+file);
}
var movements=new CategoryData(["Dairy","Pantry","Household","Hardware"],[
    new("Received","MAD",[540m,420m,150m,260m]),
    new("Removed","MAD",[-240m,-180m,-70m,-100m])],"MAD");
Save("gallery-01-grouped-column",SvgCharts.RenderBars(new(movements,BarLayout.Grouped),"Incoming & outgoing • value","Synthetic stock movement cost values in DH.",width:640,height:330));
Save("gallery-02-stacked-bar",SvgCharts.RenderBars(new(movements,BarLayout.Stacked),"Movement mix • value","Diverging signed movement contributions in DH.",orientation:BarOrientation.Horizontal,width:640,height:330,theme:ChartTheme.Dark));
Save("gallery-03-area",SvgCharts.RenderArea(new(points),0,13,"Receiving cost • 14 days","Synthetic daily receiving costs; not sales or profit.",640,330,xLabel:x=>day.AddDays(x).ToString("dd MMM"),yLabel:y=>$"{y:N0} DH"));
var health=new CategoryData(["Healthy","Low stock","Out of stock"],[new("Products","products",[149m,23m,8m])],"products");
Save("gallery-04-donut",SvgCharts.RenderPie(new(health),"Stock health • 180 products","Synthetic inventory counts by stock status.",innerRadius:.6,width:640,height:330,palette:["#087B68","#AD6423","#BD4358"]));
var value=new CategoryData(["Dairy","Pantry","Household","Hardware"],[new("Cost","MAD",[540m,420m,150m,260m])],"MAD");
Save("gallery-05-pie",SvgCharts.RenderPie(new(value),"Inventory value • by category","Synthetic purchase-cost totals, not profit.",width:640,height:330,theme:ChartTheme.Dark));
Save("gallery-06-scatter",SvgCharts.RenderScatter(new([new(10,95),new(22,165),new(25,180),new(39,220),new(42,250),new(48,290),new(55,350),new(21,320)]),new(0,60,0,400),"Quantity vs purchase value","Synthetic same-unit SKUs. X: pieces; Y: MAD.",640,330,xLabel:x=>$"{x:N0} pcs",yLabel:y=>$"{y:N0} DH"));
Save("gallery-07-sparkline",SvgCharts.RenderSparkline(new(points),0,13,"Receiving trend","Synthetic two-week receiving costs.",640,108,ChartTheme.Dark));
var arabic=new CategoryData(["الألبان","البقالة","المنزل","الأدوات"],[
    new("الوارد","درهم",[540m,420m,150m,260m]),new("الصادر","درهم",[-240m,-180m,-70m,-100m])],"درهم");
Save("gallery-08-rtl",SvgCharts.RenderBars(new(arabic,BarLayout.Grouped),"حركة المخزون • القيمة","بيانات توضيحية فقط.",width:640,height:330,rightToLeft:true));
