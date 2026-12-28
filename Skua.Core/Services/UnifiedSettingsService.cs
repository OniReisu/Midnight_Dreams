using Skua.Core.Models;
using System.Collections.Specialized;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;

namespace Skua.Core.Services;

public class UnifiedSettingsService
{
    private readonly string _clientSettingsFile;
    private readonly string _managerSettingsFile;
    private readonly object _lock = new();
    private SettingsRoot _root = SettingsRoot.CreateDefaults();
    private AppRole _currentRole;
    private bool _initialized = false;
    private readonly Mutex _fileMutex;

    public UnifiedSettingsService()
    {
        ClientFileSources.EnsureInitialized();
        _clientSettingsFile = Path.Combine(ClientFileSources.SkuaDIR, "ClientSettings.json");
        _managerSettingsFile = Path.Combine(ClientFileSources.SkuaDIR, "ManagerSettings.json");

        Directory.CreateDirectory(ClientFileSources.SkuaDIR);

        _fileMutex = new Mutex(false, ClientFileSources.GlobalName("VibeSkua.Settings.IO"));
    }

    public void Initialize(AppRole role)
    {
        lock (_lock)
        {
            if (_initialized)
                return;

            _currentRole = role;
            bool held = false;

            try
            {
                held = AcquireFileMutex();

                if (!File.Exists(ClientFileSources.SkuaSettingsDIR))
                {
                    if (!MigrateOldSettings())
                    {
                        _root = SettingsRoot.CreateDefaults();
                    }
                }
                else
                {
                    _seenFile = true;
                    LoadSettings();
                }

                EnsureRoleDefaults();
                RememberRoster();
                _initialized = true;
            }
            catch (Exception ex)
            {
                Audit("Initialization failed", ex);
                _root = SettingsRoot.CreateDefaults();
                _initialized = true;
            }
            finally
            {
                if (held) _fileMutex.ReleaseMutex();
            }
        }
    }

    public bool TryGet<T>(string key, out T? value)
    {
        lock (_lock)
        {
            try
            {
                PropertyInfo? sharedProp = FindPropertyByJsonName(_root.Shared.GetType(), key);
                if (sharedProp != null)
                {
                    object? sharedVal = sharedProp.GetValue(_root.Shared);
                    if (sharedVal is not null && !IsDefaultOrEmpty(sharedVal))
                    {
                        if (typeof(T).IsAssignableFrom(sharedVal.GetType()))
                        {
                            value = (T)sharedVal;
                            return true;
                        }
                    }
                }

                if (_currentRole == AppRole.Manager)
                {
                    PropertyInfo? managerProp = FindPropertyByJsonName(_root.Manager.GetType(), key);
                    if (managerProp != null)
                    {
                        object? managerVal = managerProp.GetValue(_root.Manager);
                        if (managerVal is not null && !IsDefaultOrEmpty(managerVal))
                        {
                            if (typeof(T).IsAssignableFrom(managerVal.GetType()))
                            {
                                value = (T)managerVal;
                                return true;
                            }
                        }
                    }

                    PropertyInfo? clientProp = FindPropertyByJsonName(_root.Client.GetType(), key);
                    if (clientProp != null)
                    {
                        object? clientVal = clientProp.GetValue(_root.Client);
                        if (clientVal is not null && !IsDefaultOrEmpty(clientVal))
                        {
                            if (typeof(T).IsAssignableFrom(clientVal.GetType()))
                            {
                                value = (T)clientVal;
                                return true;
                            }
                        }
                    }
                }
                else
                {
                    PropertyInfo? clientProp = FindPropertyByJsonName(_root.Client.GetType(), key);
                    if (clientProp != null)
                    {
                        object? clientVal = clientProp.GetValue(_root.Client);
                        if (clientVal is not null && !IsDefaultOrEmpty(clientVal))
                        {
                            if (typeof(T).IsAssignableFrom(clientVal.GetType()))
                            {
                                value = (T)clientVal;
                                return true;
                            }
                        }
                    }

                    PropertyInfo? managerProp = FindPropertyByJsonName(_root.Manager.GetType(), key);
                    if (managerProp != null)
                    {
                        object? managerVal = managerProp.GetValue(_root.Manager);
                        if (managerVal is not null && !IsDefaultOrEmpty(managerVal))
                        {
                            if (typeof(T).IsAssignableFrom(managerVal.GetType()))
                            {
                                value = (T)managerVal;
                                return true;
                            }
                        }
                    }
                }

                if (sharedProp != null)
                {
                    object? sVal = sharedProp.GetValue(_root.Shared);
                    if (sVal is not null && typeof(T).IsAssignableFrom(sVal.GetType()))
                    {
                        value = (T)sVal;
                        return true;
                    }
                }
            }
            catch (Exception)
            {
            }

            value = default;
            return false;
        }
    }

    public T? Get<T>(string key)
    {
        TryGet<T>(key, out T? value);
        return value;
    }

    private static bool IsDefaultOrEmpty(object val)
    {
        if (val is string s)
            return string.IsNullOrEmpty(s);
        if (val is StringCollection sc)
            return sc.Count == 0;
        return false;
    }

    public T Get<T>(string key, T defaultValue)
    {
        if (TryGet<T>(key, out T? value) && value is not null)
        {
            if (value is string s && string.IsNullOrEmpty(s) && defaultValue is string defaultStr && !string.IsNullOrEmpty(defaultStr))
                return defaultValue;

            return value;
        }
        return defaultValue;
    }

    // One transaction across every Manager and game client. Locking just the
    // final rename let old processes replace the entire roster on an unrelated edit.
    private bool _seenFile;
    private string? _lastSavedJson;
    private string? _lastGeneration;
    private static string GenerationFile => ClientFileSources.SkuaSettingsDIR + ".generation";
    private HashSet<string> _knownNames = new(StringComparer.OrdinalIgnoreCase);
    private void RememberRoster()
    {
        _knownNames = new(_root.Manager.ManagedAccounts.Keys, StringComparer.OrdinalIgnoreCase);
    }

    private SettingsRoot CurrentForWrite()
    {
        if (!File.Exists(ClientFileSources.SkuaSettingsDIR))
        {
            if (_seenFile) throw new IOException("Existing settings unavailable.");
            return SettingsRoot.CreateDefaults();
        }
        _seenFile = true;
        try { return ReadSettingsFile() ?? throw new InvalidDataException("No settings object."); }
        catch (System.Text.Json.JsonException) when (_lastSavedJson != null && _lastGeneration != null &&
            File.ReadAllText(GenerationFile) == _lastGeneration)
        {
            // Only the last successful writer can recover its own committed snapshot.
            // Keep damaged bytes before any replacement. Never recover from defaults.
            var path = ClientFileSources.SkuaSettingsDIR;
            File.Copy(path, path + ".corrupt-" + Guid.NewGuid().ToString("N"), false);
            return JsonSerializer.Deserialize<SettingsRoot>(_lastSavedJson, GetJsonOptions())
                ?? throw new InvalidDataException("Invalid recovery snapshot.");
        }
    }

    private Dictionary<string, AccountData> MergeAccounts(
        Dictionary<string, AccountData> disk, Dictionary<string, AccountData> proposed)
    {
        var merged = new Dictionary<string, AccountData>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in proposed)
        {
            if (string.IsNullOrWhiteSpace(entry.Key) || entry.Value == null)
                continue;
            if (disk.TryGetValue(entry.Key, out var saved))
            {
                // Client scripts edit tags only. Neither a stale client nor an
                // empty password field should overwrite a working login.
                if (_currentRole == AppRole.Client)
                {
                    saved.Tags = entry.Value.Tags ?? new();
                    merged[entry.Key] = saved;
                }
                else
                {
                    if (string.IsNullOrEmpty(entry.Value.Password)) entry.Value.Password = saved.Password;
                    merged[entry.Key] = entry.Value;
                }
            }
            else if (_currentRole == AppRole.Manager && !_knownNames.Contains(entry.Key))
                merged[entry.Key] = entry.Value;
        }
        // Missing rows are not delete commands. Retain new and filtered rows.
        foreach (var entry in disk) merged.TryAdd(entry.Key, entry.Value);
        return merged;
    }

    public void Set<T>(string key, T value)
    {
        lock (_lock)
        {
            bool held = false;
            SettingsRoot previous = _root;
            try
            {
                held = AcquireFileMutex();
                var current = CurrentForWrite();
                var shared = FindPropertyByJsonName(current.Shared.GetType(), key);
                var client = FindPropertyByJsonName(current.Client.GetType(), key);
                var manager = FindPropertyByJsonName(current.Manager.GetType(), key);
                if (shared == null && client == null && manager == null) return;
                shared?.SetValue(current.Shared, value);
                client?.SetValue(current.Client, value);
                bool roster = manager?.Name == nameof(ManagerSettings.ManagedAccounts);
                if (roster)
                {
                    if (value is not Dictionary<string, AccountData> rows) return;
                    current.Manager.ManagedAccounts = MergeAccounts(current.Manager.ManagedAccounts, rows);
                }
                else manager?.SetValue(current.Manager, value);
                _root = current;
                SaveSettings();
                if (roster) RememberRoster();
            }
            catch (Exception ex)
            {
                _root = previous;
                Audit("Save blocked", ex);
                throw new InvalidOperationException("Could not save settings. Existing data preserved.");
            }
            finally { if (held) _fileMutex.ReleaseMutex(); }
        }
    }

    // Only the Manager's two confirmed removal commands call this method.
    // Delete from the latest file by identity, never by list position or omission.
    public bool RemoveConfirmedAccounts(IEnumerable<string> names)
    {
        lock (_lock)
        {
            if (_currentRole != AppRole.Manager) return false;
            var selected = names.Where(n => !string.IsNullOrWhiteSpace(n))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (selected.Count == 0) return false;
            SettingsRoot previous = _root;
            bool held = false;
            try
            {
                held = AcquireFileMutex();
                var current = CurrentForWrite();
                if (!selected.All(current.Manager.ManagedAccounts.ContainsKey)) return false;
                foreach (string name in selected) current.Manager.ManagedAccounts.Remove(name);
                foreach (var group in current.Manager.AccountGroups ?? new())
                    group.Accounts?.RemoveAll(selected.Contains);
                _root = current;
                SaveSettings();
                RememberRoster();
                Audit($"Confirmed removal count={selected.Count}");
                return true;
            }
            catch (Exception ex)
            {
                _root = previous;
                Audit("Removal failed", ex);
                return false;
            }
            finally { if (held) _fileMutex.ReleaseMutex(); }
        }
    }

    private void Audit(string action, Exception? failure = null)
    {
        try
        {
            File.AppendAllText(Path.Combine(ClientFileSources.SkuaDIR,"SettingsHealth.log"),
                $"{DateTimeOffset.Now:O} {_currentRole} pid={Environment.ProcessId} {action} {failure?.GetType().Name}\n");
        }
        catch { /* Diagnostics must not change the outcome of a save. */ }
    }

    public SharedSettings GetShared()
    {
        return _root.Shared;
    }

    public ClientSettings GetClient()
    {
        return _root.Client;
    }

    public ManagerSettings GetManager()
    {
        return _root.Manager;
    }

    private bool MigrateOldSettings()
    {
        try
        {
            bool clientExists = File.Exists(_clientSettingsFile);
            bool managerExists = File.Exists(_managerSettingsFile);

            if (!clientExists && !managerExists)
                return false;

            SettingsRoot newRoot = SettingsRoot.CreateDefaults();

            if (clientExists && managerExists)
            {
                Dictionary<string, object> clientData = LoadOldFile(_clientSettingsFile);
                Dictionary<string, object> managerData = LoadOldFile(_managerSettingsFile);

                MergeClientSettings(newRoot, clientData);
                MergeManagerSettings(newRoot, managerData);
                MergeSharedSettings(newRoot, managerData);
            }
            else if (clientExists)
            {
                Dictionary<string, object> clientData = LoadOldFile(_clientSettingsFile);
                MergeClientSettings(newRoot, clientData);
                MergeSharedSettings(newRoot, clientData);
            }
            else
            {
                Dictionary<string, object> managerData = LoadOldFile(_managerSettingsFile);
                MergeManagerSettings(newRoot, managerData);
                MergeSharedSettings(newRoot, managerData);
            }

            _root = newRoot;
            SaveSettings();

            string backupFile = ClientFileSources.SkuaSettingsDIR + ".bak";
            if (File.Exists(ClientFileSources.SkuaSettingsDIR) && !File.Exists(backupFile))
            {
                try { File.Copy(ClientFileSources.SkuaSettingsDIR, backupFile, overwrite: false); } catch { }
            }

            if (clientExists)
            {
                try { File.Delete(_clientSettingsFile); } catch { }
            }
            if (managerExists)
            {
                try { File.Delete(_managerSettingsFile); } catch { }
            }

            return true;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Migration failed: {ex.Message}");
            return false;
        }
    }

    private Dictionary<string, object> LoadOldFile(string filePath)
    {
        try
        {
            if (File.Exists(filePath))
            {
                string json = File.ReadAllText(filePath);
                JsonSerializerOptions options = GetJsonOptions();
                return JsonSerializer.Deserialize<Dictionary<string, object>>(json, options) ?? new();
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error loading old settings file {filePath}: {ex.Message}");
        }

        return new();
    }

    private void MergeClientSettings(SettingsRoot newRoot, Dictionary<string, object> oldData)
    {
        if (oldData.TryGetValue("AnimationFrameRate", out object? val))
            if (int.TryParse(val?.ToString(), out int framerate))
                newRoot.Client.AnimationFrameRate = framerate;

        if (oldData.TryGetValue("CheckAdvanceSkillSetsUpdates", out val))
            if (bool.TryParse(val?.ToString(), out bool check))
                newRoot.Client.CheckAdvanceSkillSetsUpdates = check;

        if (oldData.TryGetValue("AutoUpdateAdvanceSkillSetsUpdates", out val))
            if (bool.TryParse(val?.ToString(), out bool autoUpdate))
                newRoot.Client.AutoUpdateAdvanceSkillSetsUpdates = autoUpdate;

        if (oldData.TryGetValue("AutoUpdateBotScripts", out val))
            if (bool.TryParse(val?.ToString(), out bool autoUpdateScripts))
                newRoot.Client.AutoUpdateBotScripts = autoUpdateScripts;

        if (oldData.TryGetValue("CheckJunkItemsUpdates", out val))
            if (bool.TryParse(val?.ToString(), out bool checkJunk))
                newRoot.Client.CheckJunkItemsUpdates = checkJunk;

        if (oldData.TryGetValue("AutoUpdateJunkItems", out val))
            if (bool.TryParse(val?.ToString(), out bool autoUpdateJunk))
                newRoot.Client.AutoUpdateJunkItems = autoUpdateJunk;

        if (oldData.TryGetValue("CheckBotScriptsUpdates", out val))
            if (bool.TryParse(val?.ToString(), out bool checkScripts))
                newRoot.Shared.CheckBotScriptsUpdates = checkScripts;

        if (oldData.TryGetValue("IgnoreGHAuth", out val))
            if (bool.TryParse(val?.ToString(), out bool ignoreAuth))
                newRoot.Client.IgnoreGHAuth = ignoreAuth;

        if (oldData.TryGetValue("UseLocalVSC", out val))
            if (bool.TryParse(val?.ToString(), out bool useLocal))
                newRoot.Client.UseLocalVSC = useLocal;

        if (oldData.TryGetValue("UserOptions", out val))
            newRoot.Client.UserOptions = ConvertToStringCollection(val);

        if (oldData.TryGetValue("FastTravels", out val))
            newRoot.Client.FastTravels = ConvertToStringCollection(val);

        if (oldData.TryGetValue("DefaultFastTravels", out val))
            newRoot.Client.DefaultFastTravels = ConvertToStringCollection(val);

        if (oldData.TryGetValue("HotKeys", out val))
            newRoot.Client.HotKeys = ConvertToStringCollection(val);

        if (oldData.TryGetValue("UpgradeRequired", out val))
            if (bool.TryParse(val?.ToString(), out bool upgrade))
                newRoot.Client.UpgradeRequired = upgrade;
    }

    private void MergeManagerSettings(SettingsRoot newRoot, Dictionary<string, object> oldData)
    {
        if (oldData.TryGetValue("CheckClientUpdates", out object? val))
            if (bool.TryParse(val?.ToString(), out bool check))
                newRoot.Manager.CheckClientUpdates = check;

        if (oldData.TryGetValue("ChangeLogActivated", out val))
            if (bool.TryParse(val?.ToString(), out bool changeLog))
                newRoot.Manager.ChangeLogActivated = changeLog;

        if (oldData.TryGetValue("syncTheme", out val))
            if (bool.TryParse(val?.ToString(), out bool syncTheme))
                newRoot.Manager.SyncTheme = syncTheme;

        if (oldData.TryGetValue("ManagedAccounts", out val))
            newRoot.Manager.ManagedAccounts = ConvertToAccountDataDictionary(val);

        if (oldData.TryGetValue("LastServer", out val))
            newRoot.Manager.LastServer = val?.ToString() ?? string.Empty;
    }

    private void MergeSharedSettings(SettingsRoot newRoot, Dictionary<string, object> oldData)
    {
        if (oldData.TryGetValue("DefaultBackground", out object? val))
            newRoot.Shared.sBG = val?.ToString() ?? "Generic2.swf";
        else if (oldData.TryGetValue("sBG", out val))
            newRoot.Shared.sBG = val?.ToString() ?? "Generic2.swf";

        if (oldData.TryGetValue("UserThemes", out val))
            newRoot.Shared.UserThemes = ConvertToStringCollection(val);

        if (oldData.TryGetValue("DefaultThemes", out val))
            newRoot.Shared.DefaultThemes = ConvertToStringCollection(val);

        if (oldData.TryGetValue("CurrentTheme", out val))
            newRoot.Shared.CurrentTheme = val?.ToString() ?? "Skua,Dark,#FF607D8B,#FF607D8B,#FF000000,#FF000000,true,4.5,Medium,All";

        if (oldData.TryGetValue("UserGitHubToken", out val))
            newRoot.Shared.UserGitHubToken = val?.ToString() ?? string.Empty;

        if (oldData.TryGetValue("ApplicationVersion", out val))
            newRoot.Shared.ApplicationVersion = val?.ToString() ?? ClientFileSources.AssemblyVersion;

        if (oldData.TryGetValue("CheckBotScriptsUpdates", out val))
            if (bool.TryParse(val?.ToString(), out bool checkScripts))
                newRoot.Shared.CheckBotScriptsUpdates = checkScripts;

        if (oldData.TryGetValue("CustomBackgroundPath", out val))
            newRoot.Shared.CustomBackgroundPath = val?.ToString();
    }

    private System.Collections.Specialized.StringCollection ConvertToStringCollection(object? value)
    {
        StringCollection collection = new();

        if (value == null)
            return collection;

        if (value is StringCollection sc)
            return sc;

        if (value is System.Collections.Specialized.StringCollection syssc)
        {
            foreach (string item in syssc)
                collection.Add(item);
            return collection;
        }

        if (value is JsonElement je)
        {
            try
            {
                List<string>? list = JsonSerializer.Deserialize<List<string>>(je.GetRawText());
                if (list != null)
                {
                    foreach (string item in list)
                        collection.Add(item);
                }
            }
            catch { /* ignored */ }
            return collection;
        }

        if (value is IEnumerable<string> enumerable)
        {
            foreach (string item in enumerable)
                collection.Add(item);
            return collection;
        }

        return collection;
    }

    private const string _legacySeparator = "{=}";
    private readonly string[] _legacyArrSeparator = { _legacySeparator };

    private Dictionary<string, AccountData> ConvertToAccountDataDictionary(object? value)
    {
        Dictionary<string, AccountData> dictionary = new(StringComparer.OrdinalIgnoreCase);

        if (value == null)
            return dictionary;

        if (value is Dictionary<string, AccountData> existing)
            return existing;

        if (value is JsonElement je)
        {
            try
            {
                if (je.ValueKind == JsonValueKind.Array)
                {
                    List<string>? list = JsonSerializer.Deserialize<List<string>>(je.GetRawText());
                    if (list != null)
                    {
                        foreach (string item in list)
                        {
                            if (item.Contains(_legacySeparator))
                            {
                                string[] info = item.Split(_legacyArrSeparator, StringSplitOptions.None);
                                if (info.Length >= 3)
                                {
                                    string displayName = info[0];
                                    string username = info[1];
                                    string password = info[2];
                                    dictionary[username] = new AccountData
                                    {
                                        DisplayName = displayName,
                                        Password = Skua.Core.Utils.CryptoUtils.Decrypt(password),
                                        Tags = new List<string>()
                                    };
                                }
                            }
                        }
                    }
                }
                else if (je.ValueKind == JsonValueKind.Object)
                {
                    JsonSerializerOptions options = GetJsonOptions();
                    Dictionary<string, AccountData>? dict = JsonSerializer.Deserialize<Dictionary<string, AccountData>>(je.GetRawText(), options);
                    if (dict != null)
                        return dict;
                }
            }
            catch { /* ignored */ }
            return dictionary;
        }

        if (value is StringCollection sc)
        {
            foreach (string item in sc)
            {
                if (item.Contains(_legacySeparator))
                {
                    string[] info = item.Split(_legacyArrSeparator, StringSplitOptions.None);
                    if (info.Length >= 3)
                    {
                        string displayName = info[0];
                        string username = info[1];
                        string password = info[2];
                        dictionary[username] = new AccountData
                        {
                            DisplayName = displayName,
                            Password = Skua.Core.Utils.CryptoUtils.Decrypt(password),
                            Tags = new List<string>()
                        };
                    }
                }
            }
            return dictionary;
        }

        return dictionary;
    }

    private void LoadSettings()
    {
        // A sharing violation is not evidence of corruption. Never remove the
        // original or save defaults over it. Re-read before any later write.
        try
        {
            _root = ReadSettingsFile() ?? throw new InvalidDataException();
            if (CleanupDeprecatedKeys()) SaveSettings();
        }
        catch (Exception ex) { Audit("Initial read failed", ex); }
    }

    /// <summary>
    /// Reads and normalizes the settings file; null when it holds no settings object. Throws on a read or parse
    /// error. Call with the file mutex held.
    /// </summary>
    private static T RetryFileAccess<T>(Func<T> action)
    {
        for (int attempt = 1; ; attempt++)
        {
            try { return action(); }
            catch (Exception ex) when ((ex is IOException or UnauthorizedAccessException) && attempt < 10)
            { System.Threading.Thread.Sleep(100); }
        }
    }

    private SettingsRoot? ReadSettingsFile()
    {
        string json = RetryFileAccess(() => File.ReadAllText(ClientFileSources.SkuaSettingsDIR));
        SettingsRoot? loaded = JsonSerializer.Deserialize<SettingsRoot>(json, GetJsonOptions());
        if (loaded == null)
            return null;

        if (loaded.FormatVersion == 0)
            loaded.FormatVersion = 1;

        loaded.Shared ??= new SharedSettings();
        loaded.Client ??= new ClientSettings();
        loaded.Manager ??= new ManagerSettings();
        if (loaded.Manager.ManagedAccounts == null)
            throw new InvalidDataException("Invalid roster.");

        loaded.Shared.InitializeDefaults();
        loaded.Client.InitializeDefaults();
        loaded.Manager.InitializeDefaults();
        return loaded;
    }

    private void SaveSettings()
    {
        bool mutexAcquired = false;
        try
        {
            mutexAcquired = AcquireFileMutex();

            string tempFile = ClientFileSources.SkuaSettingsDIR + ".tmp";

            JsonSerializerOptions options = GetJsonOptions();
            string json = JsonSerializer.Serialize(_root, options);
            var generation = Guid.NewGuid().ToString("N");
            try
            {
                File.WriteAllText(tempFile, json);
                File.WriteAllText(GenerationFile, generation);

                RetryFileAccess(() => { File.Move(tempFile, ClientFileSources.SkuaSettingsDIR, overwrite: true); return true; });
                _lastSavedJson = json;
                _lastGeneration = generation;
                _seenFile = true;
            }
            catch
            {
                try { File.Delete(tempFile); } catch { }
                throw;
            }

            // Signal cross-process settings change event
            try
            {
                using EventWaitHandle notifyEvent = new(false, EventResetMode.AutoReset, ClientFileSources.GlobalName("VibeSkua.Settings.Changed"));
                notifyEvent.Set();
            }
            catch { }
        }
        finally
        {
            if (mutexAcquired)
                _fileMutex.ReleaseMutex();
        }
    }

    private void EnsureRoleDefaults()
    {
        if (_currentRole == AppRole.Client)
        {
            _root.Client.InitializeDefaults();
        }
        else if (_currentRole == AppRole.Manager)
        {
            _root.Manager.InitializeDefaults();
        }

        _root.Shared.InitializeDefaults();
    }

    private bool CleanupDeprecatedKeys()
    {
        bool changed = false;

        if (_root.Shared.ExtensionData != null)
        {
            if (_root.Shared.ExtensionData.ContainsKey("DefaultBackground"))
            {
                if (_root.Shared.ExtensionData.TryGetValue("DefaultBackground", out object? oldValue))
                {
                    string? oldBg = oldValue?.ToString();
                    if (!string.IsNullOrEmpty(oldBg) && string.IsNullOrEmpty(_root.Shared.sBG))
                        _root.Shared.sBG = oldBg;
                }
                _root.Shared.ExtensionData.Remove("DefaultBackground");
                changed = true;
            }
        }

        if (_root.Client.ExtensionData != null)
        {
            if (_root.Client.ExtensionData.ContainsKey("CustomBackgroundPath"))
            {
                if (_root.Client.ExtensionData.TryGetValue("CustomBackgroundPath", out object? oldCustomPath))
                {
                    string? customPath = oldCustomPath?.ToString();
                    if (!string.IsNullOrEmpty(customPath) && string.IsNullOrEmpty(_root.Shared.CustomBackgroundPath))
                        _root.Shared.CustomBackgroundPath = customPath;
                }
                _root.Client.ExtensionData.Remove("CustomBackgroundPath");
                changed = true;
            }
        }

        return changed;
    }



    private JsonSerializerOptions GetJsonOptions()
    {
        JsonSerializerOptions options = new()
        {
            WriteIndented = true,
            PropertyNamingPolicy = null,
            PropertyNameCaseInsensitive = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        options.Converters.Add(new StringCollectionJsonConverter());
        options.Converters.Add(new JsonStringEnumConverter());

        return options;
    }

    private System.Reflection.PropertyInfo? FindPropertyByJsonName(Type type, string jsonName)
    {
        PropertyInfo[] properties = type.GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
        foreach (PropertyInfo prop in properties)
        {
            if (prop.GetCustomAttributes(typeof(System.Text.Json.Serialization.JsonPropertyNameAttribute), false)
                .FirstOrDefault() is System.Text.Json.Serialization.JsonPropertyNameAttribute jsonAttr && jsonAttr.Name == jsonName)
                return prop;
        }
        return null;
    }

    public void SetApplicationVersion()
    {
        try { Set("ApplicationVersion", ClientFileSources.AssemblyVersion); }
        catch (InvalidOperationException) { /* A version stamp can wait for the next start. */ }
    }

    public void ReloadSettings() => TryReloadSettings();

    /// <summary>
    /// Re-reads the settings file so changes other Nachtua processes saved are seen. On a read or parse error the
    /// settings in memory are kept and false is returned: falling back to defaults here would let the next save
    /// write those defaults over the user's file. A missing file counts as success (memory is all there is).
    /// </summary>
    public bool TryReloadSettings()
    {
        lock (_lock)
        {
            bool mutexAcquired = false;
            try
            {
                mutexAcquired = AcquireFileMutex();
                if (!File.Exists(ClientFileSources.SkuaSettingsDIR))
                    return true;

                SettingsRoot? loaded = ReadSettingsFile();
                if (loaded == null)
                {
                    Console.WriteLine("Error reloading settings: the file holds no settings; kept the current ones.");
                    return false;
                }

                _root = loaded;
                _seenFile = true;
                RememberRoster();
                if (CleanupDeprecatedKeys())
                {
                    // The loaded values are good either way; a failed cleanup save is retried by the next save.
                    try { SaveSettings(); }
                    catch (Exception ex) { Console.WriteLine($"Error saving settings cleanup: {ex.Message}"); }
                }
                return true;
            }
            catch (Exception ex)
            {
                Audit("Reload failed", ex);
                return false;
            }
            finally
            {
                if (mutexAcquired)
                    _fileMutex.ReleaseMutex();
            }
        }
    }

    /// <summary>
    /// Reloads, changes and saves one setting as a single step under the cross-process file mutex, so a value
    /// several processes edit (a shared list) never loses another process's change made in between. Returns false,
    /// and writes nothing, when the reload fails; false too when the save fails (memory then keeps the old value).
    /// <paramref name="change"/> must return a new value rather than modify the one it is given.
    /// </summary>
    public bool TryUpdate<T>(string key, T defaultValue, Func<T, T> change, out T result)
    {
        result = defaultValue;
        lock (_lock)
        {
            bool mutexAcquired = false;
            try
            {
                mutexAcquired = AcquireFileMutex();
                if (!TryReloadSettings())
                    return false;

                T next = change(Get(key, defaultValue));
                Set(key, next);
                result = next;
                return true;
            }
            catch (InvalidOperationException ex)
            {
                Console.WriteLine($"Error updating setting '{key}': {ex.Message}");
                result = Get(key, defaultValue);
                return false;
            }
            finally
            {
                if (mutexAcquired)
                    _fileMutex.ReleaseMutex();
            }
        }
    }

    // A process that exited while holding the mutex leaves it abandoned; the wait still acquires it.
    private bool AcquireFileMutex()
    {
        try
        {
            if (!_fileMutex.WaitOne(TimeSpan.FromSeconds(15))) throw new InvalidOperationException("Settings lock timed out.");
        }
        catch (AbandonedMutexException)
        {
        }
        return true;
    }

    public void Dispose()
    {
        _fileMutex?.Dispose();
    }
}

