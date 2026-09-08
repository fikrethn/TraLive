using System.IO.Compression;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace TraLive.Infrastructure;

public sealed class LanguageModelStore
{
    private readonly HttpClient _http;
    private readonly string _root;
    private readonly SemaphoreSlim _gate = new(1);
    public LanguageCatalog Catalog { get; private set; }
    public LanguageModelStore(HttpClient http, string? root = null)
    {
        _http = http; _root = Path.GetFullPath(root ?? Path.Combine(AppPaths.Root, "languages"));
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("TraLive.Assets.models.json")!;
        using var reader = new StreamReader(stream); Catalog = LanguageCatalog.Parse(reader.ReadToEnd());
    }
    public string DirectoryFor(string id)
    {
        if (id.Length is < 3 or > 32 || !id.All(c => char.IsAsciiLetter(c) || c is '_' or '-')) throw new ServiceException("ModelInvalid");
        return Path.Combine(_root, id);
    }
    public InstalledLanguage? Installed(string id)
    {
        try
        {
            var path = DirectoryFor(id);
            if (!File.Exists(Path.Combine(path, "model", "model.bin"))) return null;
            return JsonSerializer.Deserialize<InstalledLanguage>(File.ReadAllText(Path.Combine(path, "installed.json")));
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return null; }
    }
    public IReadOnlyList<InstalledLanguage> ListInstalled() => !Directory.Exists(_root) ? [] : Directory.GetDirectories(_root)
        .Select(Path.GetFileName).Where(n => n is not null && n.Length is >= 3 and <= 32 && n.All(c => char.IsAsciiLetter(c) || c is '_' or '-')).Select(n => Installed(n!)).OfType<InstalledLanguage>().OrderBy(m => m.Name).ToList();
    public bool Ready(string source, string target)
    {
        var route = Catalog.Route(source, target); return source != target && route.Count > 0 && route.All(m => Installed(m.Id) is not null);
    }
    public async Task RefreshCatalogAsync(CancellationToken token)
    {
        var json = await _http.GetStringAsync("https://raw.githubusercontent.com/argosopentech/argospm-index/main/index.json", token);
        var catalog = LanguageCatalog.Parse(json);
        if (catalog.Models.Count < 10) throw new ServiceException("ModelInvalid");
        Catalog = catalog;
    }
    public async Task<long?> GetDownloadSizeAsync(LanguageModel model, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Head, model.Url);
        using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        return response.IsSuccessStatusCode ? response.Content.Headers.ContentLength : null;
    }
    public async Task InstallAsync(LanguageModel model, IProgress<DownloadProgress>? progress, CancellationToken token)
    {
        await _gate.WaitAsync(token);
        var staging = Path.Combine(_root, ".download-" + Guid.NewGuid().ToString("N"));
        var archive = staging + ".zip";
        try
        {
            Directory.CreateDirectory(_root);
            using (var response = await _http.GetAsync(model.Url, HttpCompletionOption.ResponseHeadersRead, token))
            {
                response.EnsureSuccessStatusCode();
                var total = response.Content.Headers.ContentLength;
                if (total > 2_000_000_000) throw new ServiceException("ModelInvalid");
                if (total is > 0 && new DriveInfo(Path.GetPathRoot(_root)!).AvailableFreeSpace < total * 3 + 200_000_000) throw new ServiceException("DiskFull");
                await using var input = await response.Content.ReadAsStreamAsync(token);
                await using var output = new FileStream(archive, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true);
                var bytes = new byte[81920]; long received = 0; long lastReport = Environment.TickCount64;
                while (true)
                {
                    int count = await input.ReadAsync(bytes, token); if (count == 0) break;
                    received += count; if (received > 2_000_000_000) throw new ServiceException("ModelInvalid");
                    await output.WriteAsync(bytes.AsMemory(0, count), token);
                    if (Environment.TickCount64 - lastReport > 150) { progress?.Report(new(model.Name, received, total, "Downloading")); lastReport = Environment.TickCount64; }
                }
                if (total is not null && received != total) throw new ServiceException("DownloadFailed");
            }
            progress?.Report(new(model.Name, 0, null, "Installing"));
            await Task.Run(() => ExtractValidated(archive, staging, model, token), token);
            string hash;
            await using (var input = File.OpenRead(archive)) hash = Convert.ToHexString(await SHA256.HashDataAsync(input, token));
            var bytesInstalled = Directory.EnumerateFiles(staging, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length);
            var old = Installed(model.Id);
            var manifest = new InstalledLanguage(model.Id, old?.Name ?? model.Name, model.Version, bytesInstalled, hash, DateTimeOffset.UtcNow);
            await File.WriteAllTextAsync(Path.Combine(staging, "installed.json"), JsonSerializer.Serialize(manifest), token);
            token.ThrowIfCancellationRequested();
            var destination = DirectoryFor(model.Id); var backup = destination + ".old";
            if (Directory.Exists(backup)) Directory.Delete(backup, true);
            if (Directory.Exists(destination)) Directory.Move(destination, backup);
            try { Directory.Move(staging, destination); }
            catch { if (Directory.Exists(backup)) Directory.Move(backup, destination); throw; }
            if (Directory.Exists(backup)) Directory.Delete(backup, true);
        }
        finally
        {
            try { if (File.Exists(archive)) File.Delete(archive); if (Directory.Exists(staging)) Directory.Delete(staging, true); }
            finally { _gate.Release(); }
        }
    }
    public static void ExtractValidated(string archive, string staging, LanguageModel expected, CancellationToken token)
    {
        Directory.CreateDirectory(staging);
        var root = Path.GetFullPath(staging) + Path.DirectorySeparatorChar;
        using var zip = ZipFile.OpenRead(archive);
        var metadataEntries = zip.Entries.Where(e => e.FullName.EndsWith("/metadata.json", StringComparison.Ordinal) || e.FullName == "metadata.json").ToList();
        if (metadataEntries.Count != 1) throw new ServiceException("ModelInvalid");
        var metadataEntry = metadataEntries[0];
        if (metadataEntry.Length > 100_000) throw new ServiceException("ModelInvalid");
        using (var stream = metadataEntry.Open())
        {
            using var doc = JsonDocument.Parse(stream); var metadata = doc.RootElement;
            if (metadata.GetProperty("from_code").GetString() != expected.Source || metadata.GetProperty("to_code").GetString() != expected.Target) throw new ServiceException("ModelInvalid");
        }
        var prefix = metadataEntry.FullName[..^"metadata.json".Length]; long total = 0;
        foreach (var entry in zip.Entries)
        {
            token.ThrowIfCancellationRequested();
            if (!entry.FullName.StartsWith(prefix, StringComparison.Ordinal)) continue;
            var relative = entry.FullName[prefix.Length..];
            if (relative.Length == 0) continue;
            var target = Path.GetFullPath(Path.Combine(staging, relative));
            if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase) || relative.Contains(':')) throw new ServiceException("ModelInvalid");
            // Only model data is installed. Ignore training, Python, and optional sentence-splitter assets.
            if (!(relative.StartsWith("model/", StringComparison.Ordinal) || relative is "metadata.json" or "sentencepiece.model" or "bpe.model" || relative.StartsWith("LICENSE", StringComparison.OrdinalIgnoreCase) || relative.StartsWith("README", StringComparison.OrdinalIgnoreCase))) continue;
            if (entry.Name.Length == 0) continue;
            total += entry.Length; if (total > 3_000_000_000) throw new ServiceException("ModelInvalid");
            Directory.CreateDirectory(Path.GetDirectoryName(target)!); entry.ExtractToFile(target, false);
        }
        if (!File.Exists(Path.Combine(staging, "model", "model.bin")) || !(File.Exists(Path.Combine(staging, "sentencepiece.model")) || File.Exists(Path.Combine(staging, "bpe.model")))) throw new ServiceException("ModelInvalid");
    }
    public async Task DeleteAsync(string id, CancellationToken token)
    {
        await _gate.WaitAsync(token);
        try { var path = DirectoryFor(id); if (Directory.Exists(path)) await Task.Run(() => Directory.Delete(path, true), token); }
        finally { _gate.Release(); }
    }
    public void Rename(string id, string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 80) throw new ServiceException("NameInvalid");
        var installed = Installed(id) ?? throw new ServiceException("ModelsMissing");
        AppPaths.AtomicWrite(Path.Combine(DirectoryFor(id), "installed.json"), JsonSerializer.SerializeToUtf8Bytes(installed with { Name = name.Trim() }));
    }
}
