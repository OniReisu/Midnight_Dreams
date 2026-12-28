using Skua.Core.Scripts;
int passed=0;
void Check(bool b){if(!b)throw new Exception($"Test {passed+1} failed");passed++;}
var bag = new Dictionary<string,int>();
(string,int) Next(bool mem=false)=>Daily.Needed(k=>bag.GetValueOrDefault(k),mem);
Check(Next()==("Silver",1));
bag["Sanctified Silver"]=1;
Check(Next()==("Copper",1));
bag["Blinding Mace of Destiny"]=1;
Check(Next()==("Barium",1));
bag["Blinding Light of Destiny"]=1;
Check(Next()==("Gold",1));
bag["Glorious Gold of Destiny"]=1;
Check(Next()==("Platinum",1));
bag["Sanctified Light of Destiny"]=1;
bag["Barium of Doom"]=1;
bag["Energized Blade"]=1;
Check(Next()==("Barium",1));
bag["Barium"]=1;
Check(Next()==("",0));
Check(Next(true)==("Arsenic",1));
bag["Accursed Arsenic"]=1;
Check(Next(true)==("Chromium",1));
bag["Sepulchure's DoomKnight Armor"]=1;
Check(Next(true)==("",0));
var w=new CooldownWatch();
const long epoch=1_800_000_000_000;
var hotbar=new Newtonsoft.Json.Linq.JArray();
for(int slot=0;slot<6;slot++)
    hotbar.Add(new Newtonsoft.Json.Linq.JObject { ["ts"]=epoch-50_000,["cd"]=6000,["mp"]=20 });
CooldownWatch.Result Tick(int t, int mask=8, int mana=100, string session="Guardian", bool cc=false,
    bool gcd=false, double haste=0) =>
    w.Observe(1000L*t, session, hotbar, epoch+1000L*t, haste, mana, gcd,
        i=>{Check(i>=1 && i<=4);return (mask & (1<<(i-1)))==0;},()=>cc);

// One frozen nuke, three other skills continuously progressing. A potion
// and autoattack are frozen too and must never count as a second skill.
for(int t=0;t<=70;t++)
{
    hotbar[1+t%3]!["ts"]=epoch+1000L*t;
    var e=Tick(t,mask:8,gcd:t%5==2);
    Check(e.Suspect==(t==15?8:0));
    Check(e.Warning==(t==30?8:0));
    Check(e.Confirm==(t==60?8:0));
}
Check(CooldownWatch.Keys(8)=="5");
Check(CooldownWatch.Keys(15)=="2, 3, 4, 5");
for(int slot=1;slot<=4;slot++)hotbar[slot]!["ts"]=epoch-50_000;
w.Reset();
// Second skill blocked 10 seconds later. Each needs 30 seconds.
for(int t=0;t<=75;t++)
{
    var e=Tick(t,t<10?1:9);
    Check(e.Confirm==(t==40?9:0));
}
w.Reset();
for(int t=0;t<=70;t++)
{
    if(t==14)hotbar[4]!["ts"]=epoch+t*1000L;
    var e=Tick(t,8);
    Check(e.Confirm==0);
}
hotbar[4]!["ts"]=epoch-50_000;
foreach(var reason in new[]{"mana","cc","session","ready","missing","pause","gcd","gap"})
{
    w.Reset();
    for(int t=0;t<=74;t++)
    {
        bool at=t>=25 && t<=35;
        if(at && reason=="gap")continue;
        if(at && reason=="pause")w.Reset();
        hotbar[4]!["ts"]=at && reason=="missing"?0:epoch-50_000;
        var result=Tick(t,at && reason=="ready"?0:8,at && reason=="mana"?5:100,
            at && reason=="session"?"Other":"Guardian",at && reason=="cc",at && reason=="gcd");
        Check(result.Confirm==0);
    }
}
// Mana for another slot must not affect the stuck one.
w.Reset();
hotbar[1]!["mp"]=1000;
for(int t=0;t<=60;t++)
    Check(Tick(t,9).Confirm==(t==60?8:0));
w.Reset();
hotbar[4]!["OldCD"]=140000;
for(int t=0;t<=70;t++)Check(Tick(t)==default);
hotbar[4]!["OldCD"]=null;
hotbar[1]!["mp"]=20;
// Each key can be the lone frozen skill. Ready-but-unused skills do not count.
for(int mask=1;mask<=8;mask<<=1)
{
    w.Reset();
    for(int t=0;t<=62;t+=2)
    {
        var e=Tick(t, mask);
        Check(e.Confirm==(t==60?mask:0));
    }
    Check(Tick(64,0)==default);
    for(int t=66;t<=126;t+=2)Check(Tick(t,mask).Confirm==(t==126?mask:0));
}
w.Reset();
// Simultaneously changing cooldowns on other slots must not hide skill 5.
for(int t=0;t<=64;t+=2)
{
    hotbar[2]!["mp"]="bad-data";
    hotbar[1]!["ts"]=epoch+1000L*t;
    hotbar[3]!["ts"]=epoch+1000L*t;
    Check(Tick(t,15).Confirm==(t==60?8:0));
}
w.Reset();
for(int t=0;t<=70;t+=2)Check(Tick(t,0)==default);
Check(CooldownWatch.IsControl("stun","Bash"));
Check(CooldownWatch.IsControl("","Silenced"));
Check(!CooldownWatch.IsControl("","Stun Immunity"));
Check(!CooldownWatch.OptIn(new[]{"CooldownFullRelog: False"}));
Check(!CooldownWatch.OptIn(Array.Empty<string>()));
Check(CooldownWatch.OptIn(new[]{"CooldownFullRelog: True"}));
Check(w.Reserve(200000));
w.Reset();
Check(!w.Reserve(300000));
Check(w.Reserve(1100000));
Console.WriteLine($"Passed {passed} metal and cooldown checks.");
if(args.Length==1)
{
    var catalog=Newtonsoft.Json.JsonConvert.DeserializeObject<Skua.Core.Models.GitHub.ScriptInfo[]>(File.ReadAllText(args[0]))!;
    int pending=catalog.Count(s=>!s.Downloaded || s.Outdated);
    Console.WriteLine($"Catalogue {catalog.Length}, pending {pending}");
    Check(pending==0);
    var preview=await Skua.Core.Services.ProtectedScripts.RunAsync(catalog,"preview",default);
    Console.WriteLine(preview);
    Check(preview.Contains("Keep local edit CoreBots.cs") && preview.Contains("Keep local edit Dailies/MineCrafting.cs"));
}
