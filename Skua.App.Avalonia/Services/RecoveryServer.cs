namespace Skua.App.Avalonia.Services;

internal static class RecoveryServer
{
    // Several worlds share a socket. Use the connected world name from Flash.
    internal static string Name(string? live,string? lastConnected)
    {
        string value=live?.Trim().Trim('"').Trim() ?? "";
        return value is "" or "null" or "undefined" or "objServerInfo.sName"
            ? lastConnected?.Trim() ?? "" : value;
    }
}
