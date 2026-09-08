using System.Text;
using System.Text.RegularExpressions;

namespace TraLive.Core;

public static partial class TextNormalizer
{
    [GeneratedRegex(@"\s+")] private static partial Regex Whitespace();
    public static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var lines = text.Normalize(NormalizationForm.FormKC).Replace("\u200B", "").Replace("\r", "").Split('\n');
        var clean = new List<string>();
        foreach (var line in lines)
        {
            var value = Whitespace().Replace(line, " ").Trim();
            if (value.Length > 0 && (clean.Count == 0 || clean[^1] != value)) clean.Add(value);
        }
        var result = string.Join(" ", clean);
        // Retain short meaningful words, including single CJK characters.
        if (!result.Any(char.IsLetterOrDigit)) return "";
        if (result.Length == 1 && result[0] < 0x2E80) return "";
        return result.Length <= 5000 ? result : result[..5000];
    }
}

public sealed class TextChangeDetector
{
    private string? _last;
    public bool HasChanged(string text) => !string.Equals(_last, text, StringComparison.Ordinal);
    public void Commit(string text) => _last = text;
    public void Reset() => _last = null;
}

public sealed class TranslationCache
{
    private readonly object _gate = new();
    private readonly Dictionary<string, LinkedListNode<(string Key, string Value)>> _entries = new();
    private readonly LinkedList<(string Key, string Value)> _lru = new();
    public int Count { get { lock (_gate) return _entries.Count; } }
    public static string Key(string provider, string source, string target, string text) => System.Text.Json.JsonSerializer.Serialize(new[] { provider, source, target, text });
    public bool TryGet(string key, out string value)
    {
        lock (_gate)
        {
            if (!_entries.TryGetValue(key, out var node)) { value = ""; return false; }
            _lru.Remove(node); _lru.AddFirst(node); value = node.Value.Value; return true;
        }
    }
    public void Set(string key, string value, int capacity)
    {
        lock (_gate)
        {
            if (_entries.Remove(key, out var old)) _lru.Remove(old);
            _entries[key] = _lru.AddFirst((key, value));
            while (_entries.Count > Math.Max(1, capacity))
            {
                var last = _lru.Last!; _entries.Remove(last.Value.Key); _lru.RemoveLast();
            }
        }
    }
    public void Clear() { lock (_gate) { _entries.Clear(); _lru.Clear(); } }
}
