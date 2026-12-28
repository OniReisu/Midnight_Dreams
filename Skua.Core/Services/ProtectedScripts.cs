using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Skua.Core.Models.GitHub;

namespace Skua.Core.Services;

public static class ProtectedScripts
{
    public static async Task<string> RunAsync(IEnumerable<ScriptInfo> scripts, string mode, CancellationToken token)
    {
        var home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NachtuaCoreSync");
        var helper = Path.Combine(home, "safe_update.py");
        if (!File.Exists(helper)) throw new InvalidOperationException("Protected updater is missing. No scripts were written.");
        var python = File.ReadAllText(Path.Combine(home, "python.path")).Trim();
        if (!Path.IsPathFullyQualified(python) || !File.Exists(python))
            throw new InvalidOperationException("Protected updater runtime missing.");
        var files = scripts.Select(s => new { path = s.FilePath.Replace('\\','/'), sha256 = s.Sha256 }).ToArray();
        string payload = JsonSerializer.Serialize(new { mode, files });
        token.ThrowIfCancellationRequested();
        var start = new ProcessStartInfo(python)
        {
            WorkingDirectory = home, CreateNoWindow = true, UseShellExecute = false,
            RedirectStandardInput = true, RedirectStandardError = true, RedirectStandardOutput = true,
            ArgumentList = { "-I", "-B", "-X", "utf8", helper }
        };
        using var process = Process.Start(start) ?? throw new IOException("Cannot launch the protected updater.");
        // The helper owns rollback. Never interrupt a commit or abandon its journal.
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        await process.StandardInput.WriteAsync(payload).ConfigureAwait(false);
        process.StandardInput.Close();
        await process.WaitForExitAsync().ConfigureAwait(false);
        var result = (await output).Trim();
        var failure = (await error).Trim();
        if (process.ExitCode != 0) throw new IOException(failure.Length > 0 ? failure : "Protected update failed.");
        return result;
    }
}
