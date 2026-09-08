using TraLive.Core;
using Xunit;

namespace TraLive.Tests;
public sealed class LanguageCatalogTests
{
    private static LanguageModel Model(string from, string to, string version = "1.0") => new() { Source = from, Target = to, Version = version, Links = ["https://argos-net.com/v1/test.argosmodel"] };
    [Fact] public void PrefersDirectRouteAndLatestVersion()
    {
        var catalog = new LanguageCatalog([Model("tr", "en"), Model("en", "de"), Model("tr", "de"), Model("tr", "de", "2.0")]);
        var route = catalog.Route("tr", "de"); Assert.Single(route); Assert.Equal("2.0", route[0].Version);
    }
    [Fact] public void PivotsOnlyWhenBothDirectionsExist()
    {
        var catalog = new LanguageCatalog([Model("tr", "en"), Model("en", "de")]);
        Assert.Equal(new[] { "tr_en", "en_de" }, catalog.Route("tr", "de").Select(m => m.Id));
        Assert.Empty(catalog.Route("de", "tr")); Assert.Empty(catalog.Route("en", "en"));
    }
    [Fact] public void RejectsUnsafeCatalogEntries()
    {
        var catalog = new LanguageCatalog([Model("../x", "en"), Model("en", "tr") with { Links = ["https://example.org/model"] }, Model("en", "de")]);
        Assert.Single(catalog.Models); Assert.Equal("en_de", catalog.Models[0].Id);
    }
    [Fact] public void StartsInEnglishWithoutAccountSetup()
    { var settings = new AppSettings(); Assert.Equal("en", settings.UiLanguage); Assert.Equal("Local", settings.Provider); Assert.False(settings.WelcomeCompleted); }
}
