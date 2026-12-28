using Skua.Core.Scripts;
using System.Text.Json;
var stamp=new DateTimeOffset(2026,12,20,17,30,0,TimeSpan.Zero);
void Check(bool ok,string label){if(!ok)throw new Exception(label);}
if(args.Length==2 && args[0]=="--seed")
{
    FrostvalGifts.Seed(args[1],Console.In.ReadToEnd().Split('\n',StringSplitOptions.RemoveEmptyEntries),DateTimeOffset.UtcNow);
    return;
}
var root=Directory.CreateTempSubdirectory("NachtuaAC-").FullName;
try
{
    const string gift="<font color='#ffd700'>You've received 1,250 AdventureCoins from other players! Happy Frostval!</font>";
    Check(FrostvalGifts.Parse(gift)==1250,"Formatted player gift");
    Check(FrostvalGifts.Parse("You received a gift of 500 ACs from another player!")==500,"AC abbreviation");
    Check(FrostvalGifts.Parse("You donated 250 ACs to other players")==0 &&
        FrostvalGifts.Parse("You sent 250 ACs to another player")==0 &&
        FrostvalGifts.Parse("You gifted 250 ACs from other players' donations")==0 &&
        FrostvalGifts.Parse("You have sent 250 AdventureCoins from other players' gifts")==0 &&
        FrostvalGifts.Parse("You can receive 250 ACs from other players")==0 &&
        FrostvalGifts.Parse("Buy 1,000 AdventureCoins today!")==0 &&
        FrostvalGifts.Parse("You earned 500 ACs from a quest")==0,"Non-gift gains");
    var tracker=new FrostvalGifts(root);
    tracker.Notice("chatm",gift,stamp);
    tracker.Notice("server","You gifted 500 AdventureCoins to other players!",stamp);
    tracker.Notice("server",gift,stamp);
    tracker.Identify("Example15",stamp);
    tracker.Notice("server",gift,stamp.AddSeconds(1));
    tracker.Notice("server",gift,stamp.AddMinutes(1));
    tracker.Exit();
    tracker.Notice("server","You received 500 ACs from another player!",stamp);
    tracker.Identify("Example14",stamp);
    tracker.Flush();
    var restart=new FrostvalGifts(root);
    restart.Identify("Example15",stamp.AddMinutes(1));
    restart.Notice("server",gift,stamp.AddMinutes(1).AddSeconds(1));
    restart.Notice("server","Congratulations! You received 100 ACs from other players!",stamp.AddDays(15));
    restart.Flush();
    string Csv()=>File.ReadAllText(Path.Combine(root,"2026","totals.csv"));
    Check(Csv().Contains("Example15,2600,3,") && Csv().Contains("Example14,500,1,"),"Early login, switch, duplicate, Jan or restart totals");
    Parallel.For(0,16,i=>{
        var t=new FrostvalGifts(root);
        t.Identify("Alt "+i,stamp);t.Notice("server",gift,stamp);t.Flush();
    });
    Check(Csv().Split(",1250,1,").Length==17,"Parallel client writes");
    Check(File.ReadAllText(Path.Combine(root,"index.html")).Contains("23,100"),"Dashboard sum");
    Check(Csv().Contains("Account,ACs received,") && File.ReadAllText(Path.Combine(root,"index.html")).Contains("ACs received"),"Incoming label");
    var later=stamp.AddYears(1);
    restart.Notice("server",gift,later);restart.Flush();
    Check(Csv().Contains("Example15,2600,3,") && File.ReadAllText(Path.Combine(root,"2027","totals.csv")).Contains("1250,1,"),"Event rollover");
    Console.WriteLine("PASS: AC gift parsing, first login, chat rejection, account switching, duplicate suppression, 16 writers, dashboard, event rollover.");
}
finally{Directory.Delete(root,true);}
