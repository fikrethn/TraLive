using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;

namespace TraLive.Infrastructure;

public sealed class TranslationServices(HttpClient http, ISecretStore secrets) : ITranslationService
{
    public async Task<string> TranslateAsync(string text, AppSettings settings, CancellationToken token)
    {
        var key = secrets.Read(settings.Provider);
        if (string.IsNullOrEmpty(key)) throw new ServiceException("MissingKey");
        using var request = CreateRequest(text, settings, key);
        try
        {
            using var response = await http.SendAsync(request, token);
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden) throw new ServiceException("InvalidKey");
            if ((int)response.StatusCode is 429 or 456) throw new ServiceException("RateLimited");
            if (!response.IsSuccessStatusCode) throw new ServiceException("TranslationFailed");
            using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(token), cancellationToken: token);
            var root = json.RootElement;
            var result = settings.Provider == "DeepL" ? root.GetProperty("translations")[0].GetProperty("text").GetString() : root[0].GetProperty("translations")[0].GetProperty("text").GetString();
            return !string.IsNullOrWhiteSpace(result) ? result : throw new ServiceException("TranslationFailed");
        }
        catch (HttpRequestException) { throw new ServiceException("NetworkError"); }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { throw new ServiceException("NetworkError"); }
        catch (JsonException) { throw new ServiceException("TranslationFailed"); }
        catch (KeyNotFoundException) { throw new ServiceException("TranslationFailed"); }
        catch (InvalidOperationException) { throw new ServiceException("TranslationFailed"); }
        catch (IndexOutOfRangeException) { throw new ServiceException("TranslationFailed"); }
    }
    private static HttpRequestMessage CreateRequest(string text, AppSettings settings, string key)
    {
        if (settings.Provider == "DeepL")
        {
            var request = new HttpRequestMessage(HttpMethod.Post, settings.DeepLFree ? "https://api-free.deepl.com/v2/translate" : "https://api.deepl.com/v2/translate");
            request.Headers.Add("Authorization", "DeepL-Auth-Key " + key);
            request.Content = JsonContent.Create(new { text = new[] { text }, target_lang = settings.TargetLanguage.ToUpperInvariant() });
            return request;
        }
        var azure = new HttpRequestMessage(HttpMethod.Post, "https://api.cognitive.microsofttranslator.com/translate?api-version=3.0&to=" + Uri.EscapeDataString(settings.TargetLanguage));
        azure.Headers.Add("Ocp-Apim-Subscription-Key", key);
        if (!string.IsNullOrWhiteSpace(settings.AzureRegion)) azure.Headers.Add("Ocp-Apim-Subscription-Region", settings.AzureRegion.Trim());
        azure.Content = JsonContent.Create(new[] { new { Text = text } });
        return azure;
    }
}
