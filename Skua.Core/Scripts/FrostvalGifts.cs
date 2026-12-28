using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Skua.Core.Scripts;

// One instance per game client. No dependency on ScriptEvent subscriptions,
// since they are cleared whenever a farming script stops.
internal sealed class FrostvalGifts(string folder)
{
    private static readonly Regex Amount = new(
        @"(?<![\d,.\-])(?<n>\d{1,3}(?:,\d{3})+|\d{1,9})\s*(?:Adventure\s*Coins?|ACs?)\b\s+from\s+(?:(?:one or more |some )?other players?|another player|a fellow player|a player)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
    private static readonly Regex Tags = new("<[^>]{0,400}>",RegexOptions.None,TimeSpan.FromMilliseconds(100));
    private static readonly Regex Name = new(@"^[a-zA-Z0-9][a-zA-Z0-9_ .\-]{0,39}$");
    private readonly object gate = new();
    private string account = "";
    private Task writes = Task.CompletedTask;
    private readonly List<(int amount, DateTimeOffset at)> early = new();

    internal static int Parse(string line)
    {
        if (line.Length>4096) return 0;
        string text=Tags.Replace(WebUtility.HtmlDecode(line),"").Replace('\u00a0',' ');
        if (Regex.IsMatch(text,@"\byou(?:'ve| have)?\s+(?:just\s+|successfully\s+)?(?:sent|gifted|donated|gave)\b",
            RegexOptions.IgnoreCase,TimeSpan.FromMilliseconds(100))) return 0;
        if (Regex.IsMatch(text,@"\b(?:can|could|may|might|will|eligible|chance|total of|up to)\b(?=.{0,60}\d)",
            RegexOptions.IgnoreCase,TimeSpan.FromMilliseconds(100))) return 0;
        var m=Amount.Match(text);
        if (!m.Success || m.NextMatch().Success) return 0;
        return int.TryParse(m.Groups["n"].Value.Replace(",",""),NumberStyles.None,CultureInfo.InvariantCulture,out var n)?n:0;
    }

    public void Notice(string kind,string? line,DateTimeOffset now)
    {
        if (kind is not ("server" or "popup" or "warning") || string.IsNullOrWhiteSpace(line) ||
            !line.Contains("player",StringComparison.OrdinalIgnoreCase)) return;
        try
        {
            int amount=Parse(line);
            if (amount==0)
            {
                if (!line.Contains("from other players",StringComparison.OrdinalIgnoreCase) ||
                    !(line.Contains("AdventureCoin",StringComparison.OrdinalIgnoreCase) ||
                      line.Contains("ACs",StringComparison.OrdinalIgnoreCase))) return;
                // Flag an unfamiliar notification for review without storing chat.
                amount=-1;
            }
            lock(gate)
            {
                if (account.Length==0)
                {
                    if (early.Count<32) early.Add((amount,now));
                }
                else Queue(account,amount,now);
            }
        }
        catch(Exception ex){System.Diagnostics.Trace.WriteLine($"Frostval notice: {ex.GetType().Name}");}
    }

    public bool NeedsIdentity {get{lock(gate)return account.Length==0;}}
    public void Identify(string? name,DateTimeOffset now)
    {
        name=name?.Trim();
        if (string.IsNullOrEmpty(name) || !Name.IsMatch(name) || name.Equals("null",StringComparison.OrdinalIgnoreCase)) return;
        lock(gate)
        {
            if (account.Equals(name,StringComparison.OrdinalIgnoreCase)) return;
            account=name;
            Queue(account,0,now);
            foreach(var gift in early)
                if ((now-gift.at).Duration()<TimeSpan.FromMinutes(2)) Queue(account,gift.amount,gift.at);
            early.Clear();
        }
    }
    public void Exit(){lock(gate){account="";early.Clear();}}
    public void Flush(){Task pending;lock(gate)pending=writes;pending.Wait(5000);}

    // Never wait on the shared report lock from the Flash callback.
    private void Queue(string player,int amount,DateTimeOffset at)
    {
        writes=writes.ContinueWith(_=>{
            try{Save(folder,new[]{player},amount,at);}
            catch(Exception ex)
            {
                try{File.AppendAllText(Path.Combine(folder,"errors-"+Environment.ProcessId+".txt"),
                    $"{at:O}  {player}  {amount}  {ex.GetType().Name}\n");}catch{}
            }
        },TaskScheduler.Default);
    }

    internal sealed record Receipt(string Account,int Amount,DateTimeOffset At);
    internal sealed class Ledger
    {
        public List<string> Accounts {get;set;}=new();
        public List<string> Observed {get;set;}=new();
        public List<Receipt> Gifts {get;set;}=new();
    }
    internal static void Seed(string root,IEnumerable<string> names,DateTimeOffset now)
        => Save(root,names.Select(s=>s.Trim()).Where(n=>Name.IsMatch(n)).ToArray(),0,now,true);

    private static void Atomic(string path,string text)
    {
        string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            File.WriteAllText(tmp,text,Encoding.UTF8);
            File.Move(tmp,path,true);
        }
        finally{if(File.Exists(tmp))File.Delete(tmp);}
    }

    private static void Save(string root,string[] players,int amount,DateTimeOffset at,bool seed=false)
    {
        // January receipts belong to the preceding December gifting season.
        var eastern=TimeZoneInfo.ConvertTimeBySystemTimeZoneId(at,"Eastern Standard Time");
        int year=eastern.Month<7?eastern.Year-1:eastern.Year;
        string dir=Path.Combine(root,year.ToString(CultureInfo.InvariantCulture));
        Directory.CreateDirectory(dir);
        using var mutex=new Mutex(false,@"Local\Nachtua.FrostvalGifts.v1");
        try{if(!mutex.WaitOne(TimeSpan.FromSeconds(15)))throw new TimeoutException();}
        catch(AbandonedMutexException){}
        try
        {
            string path=Path.Combine(dir,"gifts.json");
            var book=File.Exists(path)?JsonSerializer.Deserialize<Ledger>(File.ReadAllText(path))
                ?? throw new InvalidDataException():new Ledger();
            foreach(string player in players)
            {
                string who=book.Accounts.FirstOrDefault(x=>string.Equals(x,player,StringComparison.OrdinalIgnoreCase))??player;
                if(!book.Accounts.Contains(who))book.Accounts.Add(who);
                if(!seed && !book.Observed.Contains(who))book.Observed.Add(who);
                if(amount==0)continue;
                // Identical server and popup notifications can arrive together.
                if(book.Gifts.Any(g=>g.Account==who && g.Amount==amount && (at-g.At).Duration().TotalSeconds<=5))continue;
                book.Gifts.Add(new Receipt(who,amount,at));
            }
            Atomic(path,JsonSerializer.Serialize(book));
            Render(root,dir,book,year,eastern);
        }
        finally{mutex.ReleaseMutex();}
    }

    private static void Render(string root,string dir,Ledger book,int year,DateTimeOffset now)
    {
        string Number(long n)=>n.ToString("N0",CultureInfo.InvariantCulture);
        var csv=new StringBuilder("Account,ACs received,Notices,Last gift UTC,Review,Observed\n");
        var rows=new StringBuilder();
        var totals=book.Accounts.Select(name=>{
            var gifts=book.Gifts.Where(g=>g.Account==name && g.Amount>0).ToArray();
            return new {name,sum=gifts.Sum(g=>(long)g.Amount),count=gifts.Length,
                last=gifts.Max(g=>(DateTimeOffset?)g.At),review=book.Gifts.Count(g=>g.Account==name && g.Amount<0)};
        }).OrderByDescending(a=>a.sum).ThenBy(a=>a.name,StringComparer.OrdinalIgnoreCase).ToArray();
        foreach(var a in totals)
        {
            bool seen=book.Observed.Contains(a.name);
            string last=a.last?.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture)??"";
            string status=a.review>0?$"Review {a.review}":seen?"Seen":"Awaiting login";
            csv.AppendLine($"{a.name},{a.sum},{a.count},{last},{a.review},{seen}");
            rows.AppendLine($"<tr><td>{WebUtility.HtmlEncode(a.name)}</td><td>{Number(a.sum)}</td><td>{a.count}</td><td>{last}</td><td>{status}</td></tr>");
        }
        string html=$$"""
        <!doctype html><html lang="en"><meta charset="utf-8"><meta name="viewport" content="width=device-width">
        <meta http-equiv="refresh" content="30"><title>Nachtua · Frostval {{year}}</title>
        <style>
        body{background:#0b1320;color:#edf4ff;font:16px system-ui;margin:4vh auto;padding:0 4vw;max-width:960px}
        h1{font-size:32px;margin:.3em 0}strong{font-size:36px;color:#f5d18a}
        header,a{color:#94def1}p{color:#b3c6de}table{width:100%;border-collapse:collapse;background:#111f32}
        th,td{padding:10px 14px;text-align:left;border-bottom:1px solid #293951;font-variant-numeric:tabular-nums}
        th{color:#a4c6e6}td:nth-child(2){color:#f5d18a;font-weight:bold}tr:hover{background:#1d3450}
        section{overflow:auto}header{letter-spacing:.15em;font-size:13px}</style>
        <header>NACHTUA &nbsp; / &nbsp; FROSTVAL {{year}}</header><h1>ACs received from other players</h1>
        <strong>{{Number(totals.Sum(a=>a.sum))}} ACs received</strong>
        <p>{{totals.Count(a=>a.sum>0)}} recipients · {{book.Observed.Count}} of {{totals.Length}} accounts seen · Updated {{now:MMM d, HH:mm:ss}} ET</p>
        <section><table><thead><tr><th>Account</th><th>ACs received</th><th>Notices</th><th>Last gift (UTC)</th><th>Status</th></tr></thead>
        <tbody>{{rows}}</tbody></table></section>
        <p>Totals include incoming player gifts observed by Nachtua. Sent gifts, purchases and unrecognized notices are excluded.
        <a href="{{year}}/totals.csv">Export CSV</a> · <a href="{{year}}/gifts.json">Receipt history</a></p></html>
        """;
        Atomic(Path.Combine(root,"index.html"),html);
        try{Atomic(Path.Combine(dir,"totals.csv"),csv.ToString());}
        catch(IOException){Atomic(Path.Combine(dir,"totals-latest.csv"),csv.ToString());}
    }
}
