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
