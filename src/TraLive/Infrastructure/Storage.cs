using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TraLive.Infrastructure;

public static class AppPaths
{
    public static string Root { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TraLive");
    public static void AtomicWrite(string path, byte[] bytes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        File.WriteAllBytes(temp, bytes);
        File.Move(temp, path, true);
    }
}
public sealed class SettingsStore(string? directory = null) : ISettingsService
{
    private readonly string _path = Path.Combine(directory ?? AppPaths.Root, "settings.json");
    public AppSettings Load()
    {
        try
        {
            var settings = File.Exists(_path) ? JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_path)) ?? new() : new();
            if (settings.Version < 2) { settings.Version = 2; settings.UiLanguage = "en"; settings.WelcomeCompleted = false; settings.Provider = "Local"; }
            settings.Validate(); return settings;
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { return new(); }
    }
    public void Save(AppSettings settings)
    {
        settings.Validate();
        AppPaths.AtomicWrite(_path, JsonSerializer.SerializeToUtf8Bytes(settings, new JsonSerializerOptions { WriteIndented = true }));
    }
}
public sealed class SecretStore(string? directory = null) : ISecretStore
{
    private readonly string _root = directory ?? AppPaths.Root;
    private string FileFor(string provider) => Path.Combine(_root, provider == "DeepL" ? "deepl.key" : "azure.key");
    public string Read(string provider)
    {
        var path = FileFor(provider);
        try { return File.Exists(path) ? Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(path), null, DataProtectionScope.CurrentUser)) : ""; }
        catch (Exception ex) when (ex is IOException or CryptographicException or UnauthorizedAccessException) { return ""; }
    }
    public void Write(string provider, string secret)
    {
        var path = FileFor(provider);
        if (string.IsNullOrWhiteSpace(secret)) { if (File.Exists(path)) File.Delete(path); return; }
        AppPaths.AtomicWrite(path, ProtectedData.Protect(Encoding.UTF8.GetBytes(secret.Trim()), null, DataProtectionScope.CurrentUser));
    }
}
public sealed class HistoryStore : IHistoryService
{
    private readonly string _path = Path.Combine(AppPaths.Root, "history.bin");
    private readonly object _gate = new();
    public IReadOnlyList<HistoryEntry> Load()
    {
        lock (_gate)
        {
            try { return File.Exists(_path) ? JsonSerializer.Deserialize<List<HistoryEntry>>(ProtectedData.Unprotect(File.ReadAllBytes(_path), null, DataProtectionScope.CurrentUser)) ?? [] : []; }
            catch (Exception ex) when (ex is IOException or JsonException or CryptographicException or UnauthorizedAccessException) { return []; }
        }
    }
    public void Add(HistoryEntry entry)
    {
        lock (_gate)
        {
            var entries = Load().Prepend(entry).Take(500).ToList();
            AppPaths.AtomicWrite(_path, ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(entries), null, DataProtectionScope.CurrentUser));
        }
    }
    public void Clear() { lock (_gate) { if (File.Exists(_path)) File.Delete(_path); } }
}
public sealed class AppLog(Func<AppSettings> settings) : IAppLog
{
    private readonly object _gate = new();
    public void Write(string level, string eventName, Exception? exception = null)
    {
        if (!settings().LoggingEnabled) return;
        static int Rank(string s) => s switch { "Debug" => 0, "Information" => 1, "Warning" => 2, _ => 3 };
        if (Rank(level) < Rank(settings().LogLevel)) return;
        lock (_gate)
        {
            try
            {
                Directory.CreateDirectory(AppPaths.Root);
                var path = Path.Combine(AppPaths.Root, "events.jsonl");
                if (File.Exists(path) && new FileInfo(path).Length > 1_000_000) File.Move(path, path + ".previous", true);
                // Deliberately exclude exception messages, request bodies, text and credentials.
                File.AppendAllText(path, JsonSerializer.Serialize(new { timestamp = DateTimeOffset.UtcNow, level, eventName, exceptionType = exception?.GetType().Name, methods = exception is null ? null : new System.Diagnostics.StackTrace(exception, false).GetFrames().Select(f => f.GetMethod()?.DeclaringType?.FullName + "." + f.GetMethod()?.Name).ToArray() }) + Environment.NewLine);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }
}
