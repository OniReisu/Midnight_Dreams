using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Skua.Core.Models;

namespace Skua.Manager.Avalonia.UserControls;

public partial class ArmyQueueUserControl
{
    private void ShowArmyStatus(object? sender,RoutedEventArgs args)
    {
        var rows=new StackPanel{Spacing=10,Margin=new global::Avalonia.Thickness(18)};
        var window=new Window{Title="Nachtua  /  Army status",Width=1020,Height=660,
            Content=new ScrollViewer{Content=rows,HorizontalScrollBarVisibility=global::Avalonia.Controls.Primitives.ScrollBarVisibility.Auto}};
        void Refresh()
        {
            var dir=Path.Combine(ClientFileSources.SkuaOptionsDIR,"Army","Live");
            rows.Children.Clear();
            rows.Children.Add(new TextBlock{Text="Army status    ·    "+DateTime.Now.ToString("T")+"    ·    Refreshes every 5 seconds",FontSize=19});
            try{
                if(Directory.Exists(dir))
                foreach(var f in Directory.GetFiles(dir,"*.json").OrderBy(x=>x)){
                    try{
                        using var doc=JsonDocument.Parse(File.ReadAllText(f));
                        var x=doc.RootElement;
                        string Val(string k)=>x.GetProperty(k).ToString();
                        var age=DateTime.UtcNow-x.GetProperty("At").GetDateTime();
                        string state=Val("Status");
                        if(age.TotalSeconds>45 && state!="Stopped")state="Stale";
                        string header=$"{Val("Name")}    ·    {state}    ·    {Val("Class")}    ·    {Val("Map")}-{Val("Room")}    ·    {Val("Activity")}";
                        string details=$"{x.GetProperty("Gold").GetInt64():N0} gold    /    {x.GetProperty("PerHour").GetInt64():N0} net per hour    /    {Val("TurnIns")} turn-ins    /    Last report {x.GetProperty("At").GetDateTime().ToLocalTime():g}";
                        rows.Children.Add(new StackPanel{Spacing=3,Opacity=state is "Stopped" or "Stale" ? 0.65:1, Children={
                            new TextBlock{Text=header,FontSize=16,FontWeight=global::Avalonia.Media.FontWeight.SemiBold},
                            new TextBlock{Text=details},new TextBlock{Text=Val("Reserves"),FontSize=12}}});
                    }catch(Exception){continue;}
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}
            if(rows.Children.Count==1)rows.Children.Add(new TextBlock{Text="Waiting for a script to report from this computer."});
        }
        var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(5)};
        timer.Tick+=(_,_)=>Refresh();
        window.Closed+=(_,_)=>timer.Stop();
        Refresh();window.Show();timer.Start();
    }
}
