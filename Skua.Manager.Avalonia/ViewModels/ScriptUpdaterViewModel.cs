using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Skua.Core.Interfaces;
using Skua.Core.Messaging;
using Skua.Core.Models;
using Skua.Shared.Avalonia.ViewModels;
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Skua.Manager.Avalonia.ViewModels;

public partial class ScriptUpdaterViewModel : BotControlViewModelBase
{
    public ScriptUpdaterViewModel(IGetScriptsService scriptsService)
        : base("Scripts")
    {
        _scriptsService = scriptsService;
        _progress = new Progress<string>(p => ProgressStatus = p);
        
        StrongReferenceMessenger.Default.Register<ScriptUpdaterViewModel, UpdateScriptsMessage>(this, ReceiveUpdateScriptsMessage);
    }

    private readonly IGetScriptsService _scriptsService;
    private readonly IProgress<string> _progress;

    [ObservableProperty]
    private string _status = "Ready to update scripts.";

    [ObservableProperty]
    private string? _progressStatus = null;

    [ObservableProperty]
    private bool _isBusy;

    // This singleton also handles tray commands while another tab is selected.
    private async void ReceiveUpdateScriptsMessage(ScriptUpdaterViewModel recipient, UpdateScriptsMessage message)
    {
        if (message.Reset)
        {
            await recipient.ResetScripts(default);
            return;
        }

        await recipient.UpdateScripts(default);
    }

    [RelayCommand]
    public async Task PreviewScripts(CancellationToken token)
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            Status = "Checking the catalogue...";
            await _scriptsService.RefreshScriptsAsync(_progress, token);
            var preview = await Skua.Core.Services.ProtectedScripts.RunAsync(_scriptsService.Scripts, "preview", token);
            Status = preview.Length <= 800 ? preview : preview[..800] + "\nFull list in NachtuaCoreSync/preview.txt";
        }
        catch (Exception ex) { Status = ex.Message; }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    public async Task ResetScripts(CancellationToken token)
    {
        if (IsBusy) return;
        IsBusy = true;
        Status = "Resetting scripts...";
        try
        {
            // Repair catalogue files only. Never delete the Scripts directory.
            await UpdateScriptsCore(token, true);
        }
        catch (Exception ex)
        {
            Status = $"Error resetting scripts: {ex.Message}";
            IsBusy = false;
        }
    }

    [RelayCommand]
    public async Task UpdateScripts(CancellationToken token)
    {
        if (IsBusy) return;
        IsBusy = true;
        Status = "Updating scripts...";
        try
        {
            await UpdateScriptsCore(token);
        }
        catch (Exception ex)
        {
            Status = $"Error updating scripts: {ex.Message}";
            IsBusy = false;
        }
    }

    private async Task UpdateScriptsCore(CancellationToken token, bool repair = false)
    {
        try
        {
            await _scriptsService.RefreshScriptsAsync(_progress, token);

            var targets = await Task.Run(() => _scriptsService.Scripts.Where(s => repair || !s.Downloaded || s.Outdated).ToArray(), token);
            ProgressStatus = "Verifying backup, patches and staged scripts...";
            Status = await Skua.Core.Services.ProtectedScripts.RunAsync(targets, repair ? "reset" : "apply", token);
        }
        catch (OperationCanceledException)
        {
            ProgressStatus = "Task cancelled.";
            Status = "Update cancelled.";
        }
        catch (Exception ex)
        {
            ProgressStatus = "Error occurred.";
            Status = $"Error: {ex.Message}";
        }
        finally
        {
            await Task.Delay(1000);
            IsBusy = false;
            ProgressStatus = null;
        }
    }
}
