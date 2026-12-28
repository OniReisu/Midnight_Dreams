using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Skua.Core.Interfaces;
using Skua.Core.Messaging;
using Skua.Core.Models;
using Skua.Core.Utils;
using Skua.Shared.Avalonia.ViewModels;
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Skua.Manager.Avalonia.ViewModels;

public partial class ClientUpdatesViewModel : BotControlViewModelBase
{
    public ClientUpdatesViewModel(IClientUpdateService updateService, IGetScriptsService scriptsService, IDialogService dialogService, ISettingsService settingsService)
        : base("Client Updates")
    {
        // ScriptUpdaterViewModel owns the shared update/reset message.
        StrongReferenceMessenger.Default.Register<ClientUpdatesViewModel, CheckClientUpdateMessage>(this, CheckUpdate);

        _updateService = updateService;
        _scriptsService = scriptsService;
        _dialogService = dialogService;
        _settingsService = settingsService;
        Current = ClientFileSources.AssemblyVersion;
        _progress = new Progress<string>(p => ProgressStatus = p);
    }

    private async void CheckUpdate(ClientUpdatesViewModel recipient, CheckClientUpdateMessage message)
    {
        await recipient.Refresh();

        if (recipient.UpdateVisible && recipient._dialogService.ShowMessageBox($"New update available: {recipient.Latest}\r\nDo you want to download it?", "Update Available", true) == true)
            await recipient.Update();
    }

    protected override void OnActivated()
    {
        if (Latest is null)
            Refresh();
    }

    protected override void OnDeactivated()
    {
        StrongReferenceMessenger.Default.UnregisterAll(this);
        base.OnDeactivated();
    }

    private readonly IGetScriptsService _scriptsService;
    private readonly IDialogService _dialogService;
    private readonly ISettingsService _settingsService;
    private readonly IClientUpdateService _updateService;
    private readonly IProgress<string> _progress;

    public string Current { get; }

    [ObservableProperty]
    private string _status = "Loading...";

    [ObservableProperty]
    private string? _progressStatus = null;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private bool _updateVisible;

    [ObservableProperty]
    private string? _latest;

    [RelayCommand]
    public async Task Refresh()
    {
        IsBusy = true;
        Status = "Loading...";
        try
        {
            await _updateService.CheckForUpdateAsync();
            UpdateVisible = _updateService.UpdateAvailable;
            Latest = _updateService.LatestVersion;
            Status = UpdateVisible ? $"Update available: {Latest}" : "You have the latest version";

            // Update checks never install automatically; the user must press Update.
        }
        catch
        {
            Status = "Error while checking for updates";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    public async Task Update()
    {
        if (!UpdateVisible)
            return;

        IsBusy = true;
        Status = "Downloading update...";
        try
        {
            await _updateService.DownloadUpdateAsync(_progress);
            Status = "Update downloaded successfully.";
            await Task.Delay(1000);
            ProgressStatus = null;
        }
        catch (OperationCanceledException)
        {
            Status = "Update cancelled.";
        }
        catch (Exception ex)
        {
            Status = $"Update failed: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    public async Task ResetScripts(CancellationToken token)
    {
        if (IsBusy)
            return;

        IsBusy = true;
        Status = "Resetting scripts...";
        try
        {
            // Repair catalogue files only. Never delete the Scripts directory.
            await UpdateScriptsCore(token, true);
        }
        catch (OperationCanceledException)
        {
            Status = "Reset cancelled.";
        }
        catch (Exception ex)
        {
            Status = $"Error resetting scripts: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    public async Task UpdateScripts(CancellationToken token)
    {
        if (IsBusy)
            return;

        IsBusy = true;
        Status = "Updating scripts...";
        try
        {
            await UpdateScriptsCore(token);
        }
        finally
        {
            IsBusy = false;
            ProgressStatus = null;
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
            Status = "Script update cancelled.";
        }
        catch (Exception ex)
        {
            ProgressStatus = "Update failed.";
            Status = $"Error updating scripts: {ex.Message}";
        }

        await Task.Delay(1000);
    }
}
