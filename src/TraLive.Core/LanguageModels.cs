using System.Text.Json;
using System.Text.Json.Serialization;

namespace TraLive.Core;

public sealed record LanguageModel
{
    [JsonPropertyName("from_code")] public string Source { get; init; } = "";
    [JsonPropertyName("to_code")] public string Target { get; init; } = "";
    [JsonPropertyName("from_name")] public string SourceName { get; init; } = "";
    [JsonPropertyName("to_name")] public string TargetName { get; init; } = "";
    [JsonPropertyName("package_version")] public string Version { get; init; } = "";
    [JsonPropertyName("links")] public string[] Links { get; init; } = [];
    public string Id => $"{Source}_{Target}";
    public string Name => $"{SourceName} → {TargetName}";
    public string Url => Links.FirstOrDefault(l => Uri.TryCreate(l, UriKind.Absolute, out var u) && u.Scheme == "https" && u.Host == "argos-net.com") ?? "";
}
public sealed class LanguageCatalog(IEnumerable<LanguageModel> models)
{
    public IReadOnlyList<LanguageModel> Models { get; } = models.Where(m => IsCode(m.Source) && IsCode(m.Target) && m.Url.Length > 0)
        .GroupBy(m => m.Id).Select(g => g.OrderByDescending(m => System.Version.TryParse(m.Version, out var v) ? v : new()).First()).ToList();
    private static bool IsCode(string code) => code.Length is >= 2 and <= 12 && code.All(c => char.IsAsciiLetter(c) || c == '-');
    public IReadOnlyList<LanguageChoice> Languages => Models.SelectMany(m => new[] { new LanguageChoice(m.Source, m.SourceName), new LanguageChoice(m.Target, m.TargetName) })
        .DistinctBy(l => l.Code).OrderBy(l => l.Name).ToList();
    public static LanguageCatalog Parse(string json) => new(JsonSerializer.Deserialize<List<LanguageModel>>(json) ?? []);
    public IReadOnlyList<LanguageModel> Route(string source, string target)
    {
        if (source == target) return [];
        var direct = Models.FirstOrDefault(m => m.Source == source && m.Target == target);
        if (direct is not null) return [direct];
        var first = Models.FirstOrDefault(m => m.Source == source && m.Target == "en");
        var second = Models.FirstOrDefault(m => m.Source == "en" && m.Target == target);
        return first is not null && second is not null ? [first, second] : [];
    }
}
public sealed record InstalledLanguage(string Id, string Name, string Version, long Bytes, string ArchiveSha256, DateTimeOffset InstalledAt);
public sealed record DownloadProgress(string Model, long Received, long? Total, string Stage)
{
    public double Percent => Total > 0 ? Math.Clamp(Received * 100d / Total.Value, 0, 100) : 0;
}
