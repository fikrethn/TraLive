using System.Reflection;

namespace TraLive.UI;

public sealed class Localization
{
    public static IReadOnlyList<LanguageChoice> Languages { get; } = [new("en", "English"), new("tr", "Türkçe"), new("de", "Deutsch"), new("fr", "Français"), new("es", "Español"), new("it", "Italiano"), new("pt", "Português"), new("ru", "Русский"), new("ar", "العربية"), new("ja", "日本語")];
    private static readonly Dictionary<string, string[]> Strings = Load();
    public string Language { get; set; } = "en";
    public string this[string key]
    {
        get
        {
            if (key == "TestText") return "Hello, welcome to TraLive.";
            if (!Strings.TryGetValue(key, out var row))
            {
                var alias = key switch {
                    "Running" or "OcrActive" or "Translated" => "Translating", "NoText" => "EmptyTranslation",
                    "ModelLoadFailed" or "RuntimeMissing" or "ModelInvalid" => "ModelError",
                    "LocalTranslationFailed" or "ProcessingFailed" or "SaveFailed" or "NameInvalid" or "HistoryFailed" => "Error",
                    "ColorInvalid" => "ColorError", "History" => "HistoryEnabled", _ => key };
                if (!Strings.TryGetValue(alias, out row)) return key;
            }
            var index = Languages.ToList().FindIndex(l => l.Code == Language);
            return row[Math.Max(0, index)];
        }
    }
    private static Dictionary<string, string[]> Load()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("TraLive.Assets.locales.tsv")!;
        using var reader = new StreamReader(stream); var map = new Dictionary<string, string[]>();
        while (reader.ReadLine() is { } line)
        {
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith('#')) continue;
            var cells = line.Split('|');
            if (cells.Length != Languages.Count + 1) throw new InvalidDataException("Incomplete UI translation: " + cells[0]);
            map[cells[0]] = cells[1..];
        }
        return map;
    }
}
