using Skua.Core.Models;
using ClientFileSources = Skua.Core.Services.ClientFileSources;
using Skua.Core.Services;
using System.Text.Json;
using Accounts = System.Collections.Generic.Dictionary<string, Skua.Core.Models.AccountData>;
var dir=Directory.CreateTempSubdirectory("RosterTest-");
ClientFileSources.SkuaDIR=dir.FullName;
var path=ClientFileSources.SkuaSettingsDIR;
int errors=0;
void Check(bool ok,string label){Console.WriteLine((ok?"PASS ":"FAIL ")+label);if(!ok)errors++;}
UnifiedSettingsService Open(AppRole role=AppRole.Manager)
{
    var s=new UnifiedSettingsService();s.Initialize(role);return s;
}
Accounts Dummy(int count)=>Enumerable.Range(0,count).ToDictionary(i=>"fixture"+i,i=>new AccountData{Password="dummy"+i});
int Count()=>Open().GetManager().ManagedAccounts.Count;
try
{
    var manager=Open();
    var stale=Open(AppRole.Client);
    manager.Set("ManagedAccounts",Dummy(18));
    stale.Set("LastServer","test");
    Check(Count()==18,"Client preference preserves a newer roster");
    manager.Set("ManagedAccounts",Dummy(18));
    var staleVersion=Open();
    manager.Set("ManagedAccounts",Dummy(19));
    staleVersion.SetApplicationVersion();
    Check(Count()==19,"Startup version save preserves concurrent additions");
    var original=Open();original.Set("ManagedAccounts",Dummy(18));
    int expected=Count();
    original.Set("ManagedAccounts",new Accounts());
    Check(Count()==expected,"Empty generic write cannot delete records");
    var editor=Open();editor.Set("ManagedAccounts",Dummy(18));expected=Count();
    editor.Set("ManagedAccounts",Dummy(3));
    Check(Count()==expected,"Partial view cannot remove unlisted accounts");
    var locked=Open();locked.Set("ManagedAccounts",Dummy(18));expected=Count();
    using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.None))
    {
        var retry=Open(AppRole.Client);
        try{retry.SetApplicationVersion();}catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidOperationException){}
        file.Dispose();
        retry.Set("LastServer","new");
    }
    Check(Count()==expected,"Read sharing violation cannot reset the roster");
    string safe=File.ReadAllText(path);
    File.WriteAllText(path,"{");
    var bad=Open();
    try{bad.SetApplicationVersion();}catch(InvalidOperationException){}
    Check(File.Exists(path)&&File.ReadAllText(path)=="{","Unreadable settings left intact");
    File.WriteAllText(path,safe);
    var active=Open();
    var client=Open(AppRole.Client);
    var oldManager=Open();
    var snapshot=oldManager.Get<Accounts>("ManagedAccounts")!;
    int baseline=snapshot.Count;
    active.Set("AccountGroups",new List<GroupData>{new(){Name="Group",Accounts=new(){"fixture0","fixture1","fixture2"}}});
    Check(!client.RemoveConfirmedAccounts(new[]{"fixture0"}) && Count()==baseline,"Client cannot delete");
    Check(active.RemoveConfirmedAccounts(new[]{"fixture0"}) && Count()==baseline-1,"Single confirmed removal");
    oldManager.Set("ManagedAccounts", snapshot);
    client.Set("ManagedAccounts",snapshot);
    Check(Count()==baseline-1 && !Open().GetManager().ManagedAccounts.ContainsKey("fixture0"),"Stale processes cannot restore a deleted row");
    Check(active.RemoveConfirmedAccounts(new[]{"fixture1","fixture2"}) && Count()==baseline-3 &&
        Open().GetManager().AccountGroups!.Single().Accounts.Count==0,"Confirmed batch and group references");
    var clients=Enumerable.Range(0,16).Select(_=>Open(AppRole.Client)).ToArray();
    Parallel.For(0,16,i=>{for(int j=0;j<6;j++)clients[i].Set("ApplicationVersion",j.ToString());});
    Check(Count()==baseline-3,"16 writers retain all remaining accounts");
    Check(active.RemoveConfirmedAccounts(Open().GetManager().ManagedAccounts.Keys.ToArray()) && Count()==0,"Intentional last deletion");
    foreach(var c in clients)c.SetApplicationVersion();
    Check(Count()==0,"No stale resurrection after emptying");
    active.Set("ManagedAccounts",Dummy(2));
    Check(Count()==2,"New records after explicit removal");
    var lost=Open();
    File.Move(path,path+".saved");
    lost.SetApplicationVersion();
    Check(!File.Exists(path),"Missing previously loaded file not replaced with defaults");
}
finally{dir.Delete(true);}
return errors==0?0:1;

namespace Skua.Core.Services
{
    // Tests exercise production persistence with a temporary root only.
    internal static class ClientFileSources
    {
        internal static string GlobalName(string name)=>name+Path.GetFileName(SkuaDIR);
        internal static string SkuaDIR="";
        internal static string SkuaSettingsDIR=>Path.Combine(SkuaDIR,"Skua.settings.json");
        internal static string AssemblyVersion=>"test-version";
        internal static void EnsureInitialized(){}
    }
}
