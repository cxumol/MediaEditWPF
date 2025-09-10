using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using MediaEditWPF.Models;

namespace MediaEditWPF.Services;

public class AIService
{
    private readonly HttpClient _httpClient;

    public AIService()
    {
        _httpClient = new HttpClient();
    }

    public async Task<string> GenerateCommandAsync(string userPrompt, ApplicationSettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.ChatCompUrl) ||
            string.IsNullOrWhiteSpace(settings.ApiKey) ||
            string.IsNullOrWhiteSpace(settings.ApiModel))
        {
            return "# ERROR: AI settings (API Base, Key, Model) are not configured.";
        }

        try
        {
            var requestBody = new
            {
                model = settings.ApiModel,
                messages = new[]
                {
                    new { role = "system", content = settings.ApiSystemPrompt },
                    new { role = "user", content = userPrompt }
                },
                temperature = 0.1 // Low temp for deterministic command generation
            };

            var jsonContent = JsonSerializer.Serialize(requestBody);
            var request = new HttpRequestMessage(HttpMethod.Post, settings.ChatCompUrl)
            {
                Content = new StringContent(jsonContent, Encoding.UTF8, "application/json")
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiKey);

            var response = await _httpClient.SendAsync(request);

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                return $"# ERROR: API request failed with status {response.StatusCode}. Details: {errorContent}";
            }

            var responseContent = await response.Content.ReadAsStringAsync();
            using var jsonDoc = JsonDocument.Parse(responseContent);

            if (jsonDoc.RootElement.TryGetProperty("choices", out var choices) && choices.GetArrayLength() > 0)
            {
                if (choices[0].TryGetProperty("message", out var message) && message.TryGetProperty("content", out var content))
                {
                    // Clean up potential markdown code blocks
                    var result = content.GetString() ?? string.Empty;
                    result = result.Trim();
                    if (result.StartsWith("```") && result.EndsWith("```"))
                    {
                        result = result[3..^3].Trim();
                        // Handle cases like ```bash ... ```
                        var firstNewLine = result.IndexOf('\n');
                        if (firstNewLine != -1)
                        {
                            result = result[(firstNewLine + 1)..];
                        }
                    }
                    return result;
                }
            }
            return "# ERROR: Could not parse a valid command from the AI response.";
        }
        catch (Exception ex)
        {
            return $"# ERROR: An exception occurred while contacting the AI service: {ex.Message}";
        }
    }
}