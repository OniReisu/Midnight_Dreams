// Shared with Nachtua Manager. No game calls or account store access.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CycleJson = System.Text.Json;

#nullable enable
public static class NachtuaJoeCycle
{
    public sealed class Offer
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Name { get; set; } = "";
        public string Server { get; set; } = "";
        public int Room { get; set; }
        public bool Carrier { get; set; }
        public int Mask { get; set; }
        public string[] Profiles { get; set; } = Array.Empty<string>();
        public string[] Classes { get; set; } = Array.Empty<string>();
        public long Created { get; set; } = DateTime.UtcNow.Ticks;
    }

    public sealed class Round
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string[] Seats { get; set; } = Array.Empty<string>();
        public string[] Team { get; set; } = Array.Empty<string>();
        public string[][] Inventory { get; set; } = Array.Empty<string[]>();
        public int Bit { get; set; }
        public bool Go { get; set; }
        public string FileFor(string dir,string seat,string kind) => Path.Combine(dir,Id+"-"+seat+"."+kind);
    }

    private static void Put(string path,string data)
    {
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try { File.WriteAllText(temp,data); File.Move(temp,path,true); }
        finally { if(File.Exists(temp)) File.Delete(temp); }
    }

    private static string Read(string path)
    {
        try
        {
            using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
            using var reader=new StreamReader(stream);
            return reader.ReadToEnd();
        }
        catch(IOException){return "";}
    }
    private static T? Load<T>(string path) where T:class
    {
        string data=Read(path);
        if(data.Length==0)return null;
        try {return CycleJson.JsonSerializer.Deserialize<T>(data);}
        catch(CycleJson.JsonException){return null;}
    }
    private static string? Session(string root)
    {
        string path=Path.Combine(root,"session");
        string token=Read(path);
        if(!Guid.TryParseExact(token,"N",out _) || DateTime.UtcNow-File.GetLastWriteTimeUtc(path)>TimeSpan.FromSeconds(6))
            return null;
        return Path.Combine(root,token);
    }

    public static bool Running(string root) => Session(root)!=null;
    public static bool NeedsCarrier(string root,string server,int room)
    {
        try
        {
            string? dir=Session(root);
            if(dir==null || File.Exists(Path.Combine(dir,"round")))return false;
            return Directory.EnumerateFiles(dir,"*.offer").Any(path =>
                Load<Offer>(path) is { Carrier:false } o && o.Server==server && o.Room==room
                && (o.Mask&15)!=0 && Manager.Live(path));
        }
        catch(IOException){return false;}
        catch(UnauthorizedAccessException){return false;}
    }
    public static Seat? Join(string root,string name,string server,int room,bool carrier,int mask,string[] profiles,string[] classes)
    {
        string? dir=Session(root);
        if(dir==null || string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(server)
            || room<1001 || room>99999 || (mask&15)==0 || profiles.Length!=4 || classes.Length==0)return null;
        return new Seat(root,dir,new Offer{Name=name,Server=server,Room=room,Carrier=carrier,Mask=mask&15,Profiles=profiles,Classes=classes});
    }

    public sealed class Seat : IDisposable
    {
        private readonly string root,dir,path;
        private readonly Offer offer;
        private readonly FileStream lease;
        private bool disposed;
        internal Seat(string root,string dir,Offer offer)
        {
            this.root=root; this.dir=dir; this.offer=offer;
            path=Path.Combine(dir,offer.Id+".offer");
            lease=new FileStream(path+".lock",FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None,1,FileOptions.DeleteOnClose);
            try { Put(path,CycleJson.JsonSerializer.Serialize(offer)); }
            catch {lease.Dispose();throw;}
        }
        public bool Active => !disposed && Session(root)==dir;
        public Round? Poll()
        {
            if(!Active)return null;
            var r=Load<Round>(Path.Combine(dir,"round"));
            if(r==null || r.Seats.Length!=4 || r.Team.Length!=4 || r.Inventory.Length!=4 || !Guid.TryParseExact(r.Id,"N",out _))return null;
            int i=Array.IndexOf(r.Seats,offer.Id);
            return i>=0 && offer.Carrier==(i<3) && r.Team[i]==offer.Name
                && (r.Bit==1 || r.Bit==2 || r.Bit==4 || r.Bit==8) && (offer.Mask&r.Bit)!=0 ? r : null;
        }
        public void Ready(Round r,string lineup)=>Put(r.FileFor(dir,offer.Id,"ready"),lineup);
        public void Finish(Round r,bool credit)=>Put(r.FileFor(dir,offer.Id,"done"),credit?"credit":"returned");
        public void Dispose()
        {
            if(disposed)return;
            disposed=true;
            lease.Dispose();
            try { File.Delete(path); } catch(IOException){}
        }
    }

    public sealed class Manager : IDisposable
    {
        private readonly string session,token=Guid.NewGuid().ToString("N"),dir,roundPath;
        private readonly FileStream owner;
        private readonly Dictionary<string,DateTime> later=new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> used=new();
        private Round? round;
        private DateTime deadline,pulse;
        private bool disposed;
        public int Clears {get;private set;}
        public int Waiting {get;private set;}
        public int Carriers {get;private set;}
        public string Status {get;private set;}="Waiting for clients";
        public Manager(string root)
        {
            Directory.CreateDirectory(root);
            session=Path.Combine(root,"session");
            dir=Path.Combine(root,token);
            Directory.CreateDirectory(dir);
            roundPath=Path.Combine(dir,"round");
            owner=new FileStream(Path.Combine(root,"manager.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
        }

        // An open handle proves a process still owns the offer even during a blocking boss call.
        internal static bool Live(string path)
        {
            if(!File.Exists(path))return false;
            try { using var probe=File.OpenRead(path+".lock");return false; }
            catch(FileNotFoundException){return false;}
            catch(IOException){return true;}
        }

        public void Tick()
        {
            if(disposed)return;
            var now=DateTime.UtcNow;
            if(now>=pulse){ Put(session,token); pulse=now.AddSeconds(1); }
            if(round!=null){ Advance(round,now);return; }
            var offers=Directory.EnumerateFiles(dir,"*.offer").Where(Live)
                .Select(f=>Load<Offer>(f)).OfType<Offer>()
                .Where(o=>Guid.TryParseExact(o.Id,"N",out _) && o.Profiles.Length==4 && !used.Contains(o.Id))
                .GroupBy(o=>o.Name,StringComparer.OrdinalIgnoreCase).Where(g=>g.Count()==1)
                .Select(g=>g.First()).OrderBy(o=>o.Created).ToArray();
            Carriers=offers.Count(o=>o.Carrier);
            Waiting=offers.Length-Carriers;
            Status=$"{Carriers} carriers · {Waiting} recruits · {Clears} credited clears";
            foreach(var recruit in offers.Where(o=>!o.Carrier))
            {
                for(int i=0;i<4;i++)
                {
                    int bit=1<<i;
                    if((recruit.Mask&bit)==0 || later.GetValueOrDefault(recruit.Name+"|"+bit)>now)continue;
                    var helpers=offers.Where(h=>h.Carrier && h.Room==recruit.Room && h.Server==recruit.Server
                        && (h.Mask&bit)!=0 && h.Profiles[i]==recruit.Profiles[i]).Take(3).ToArray();
                    if(helpers.Length!=3)continue;
                    var team=helpers.Append(recruit).ToArray();
                    round=new Round{Bit=bit,Team=team.Select(x=>x.Name).ToArray(),Seats=team.Select(x=>x.Id).ToArray(),
                        Inventory=team.Select(x=>x.Classes).ToArray()};
                    deadline=now.AddSeconds(25);
                    Put(roundPath,CycleJson.JsonSerializer.Serialize(round));
                    Status="Confirming the four roles";
                    return;
                }
            }
        }

        private void Advance(Round r,DateTime now)
        {
            bool Present(string id)=>Live(Path.Combine(dir,id+".offer"));
            if(!r.Go)
            {
                string[] replies=r.Seats.Select(id=>Read(r.FileFor(dir,id,"ready"))).ToArray();
                if(now>=deadline || r.Seats.Any(id=>!Present(id)) || replies.Contains("decline")
                    || replies.Where(x=>x.Length>0).Distinct().Count()>1)
                { Release(r,false);return; }
                if(replies.Any(x=>x.Length==0))return;
                r.Go=true;
                Put(roundPath,CycleJson.JsonSerializer.Serialize(r));
                Status="Daily Ultra in progress · waiting for quest credit";
                return;
            }
            // Never assign another party while a live fighter is still using the room.
            if(r.Seats.Any(id=>Present(id) && !File.Exists(r.FileFor(dir,id,"done"))))return;
            Release(r,Read(r.FileFor(dir,r.Seats[3],"done"))=="credit");
        }

        private void Release(Round r,bool credit)
        {
            File.Delete(roundPath);
            used.Add(r.Seats[3]);
            if(credit)Clears++;
            else later[r.Team[3]+"|"+r.Bit]=DateTime.UtcNow.AddMinutes(2);
            round=null;
            Status=credit?"Quest credit verified":"No clear · released team for the next recruit";
            foreach(string id in r.Seats)
                foreach(string kind in new[]{"ready","done"})File.Delete(r.FileFor(dir,id,kind));
        }

        public void Dispose()
        {
            if(disposed)return;
            disposed=true;
            try
            {
                if(Read(session)==token)File.Delete(session);
                File.Delete(roundPath);
            }
            finally { owner.Dispose(); }
        }
    }
}
