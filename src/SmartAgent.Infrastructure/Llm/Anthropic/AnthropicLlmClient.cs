
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using SmartAgent.Core.Agent;
using SmartAgent.Core.Interfaces;
using SmartAgent.Infrastructure.Llm.Shared;

namespace SmartAgent.Infrastructure.Llm.Anthropic;

public sealed class AnthropicLlmClient : ILlmClient
{
  private readonly string _model;
  private readonly string _apiKey;

  public AnthropicLlmClient(string model, string apiKey)
  {
    ArgumentException.ThrowIfNullOrWhiteSpace(model);
    ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);

    _model = model;
    _apiKey = apiKey;
  }

  public async Task<AgentDecision> GetNextActionAsync(
      AgentRequest request,
      CancellationToken cancellationToken = default)
  {
    string contextJson = AgentProtocol.BuildContext(request);

    string response = await AnthropicMessages.SendAsync(
        model: _model,
        apiKey: _apiKey,
        systemPrompt: AgentProtocol.SystemPrompt,
        contextJson: contextJson,
        schema: AgentProtocol.Schema,
        maxTokens: 16384,
        cancellationToken: cancellationToken);

    return AgentProtocol.ParseDecision(response);
  }
}
internal static class AnthropicMessages
{
  private static readonly HttpClient Http = new()
  {
    Timeout = TimeSpan.FromMinutes(5)
  };

  public static async Task<string> SendAsync(
      string model,
      string apiKey,
      string systemPrompt,
      string contextJson,
      string schema,
      int maxTokens,
      CancellationToken cancellationToken)
  {
    using var schemaDocument = JsonDocument.Parse(schema);

    var payload = new
    {
      model,
      max_tokens = maxTokens,
      system = systemPrompt,

      messages = new[]
      {
        new
        {
            role = "user",
            content = contextJson
        }
      },

      output_config = new
      {
        format = new
        {
          type = "json_schema",
          schema = schemaDocument.RootElement.Clone()
        }
      }
    };

    string json = JsonSerializer.Serialize(payload);

    using var request = new HttpRequestMessage(
        HttpMethod.Post,
        "https://api.anthropic.com/v1/messages");

    request.Headers.Add(
        "anthropic-version", "2026-10-21");

    request.Headers.Authorization =
        new AuthenticationHeaderValue("Bearer", apiKey);

    request.Content = new StringContent(
        json,
        Encoding.UTF8,
        "application/json");

    using var response = await Http.SendAsync(
        request,
        HttpCompletionOption.ResponseHeadersRead,
        cancellationToken);

    string responseJson = await response.Content
        .ReadAsStringAsync(cancellationToken);

    if (!response.IsSuccessStatusCode)
    {
      string details = responseJson.Length > 1200
          ? responseJson[..1200]
          : responseJson;

      throw new HttpRequestException(
          $"Anthropic API HTTP {(int)response.StatusCode}: {details}");
    }

    using var document = JsonDocument.Parse(responseJson);
    var root = document.RootElement;

    string stopReason =
        root.GetProperty("stop_reason").GetString() ?? "";

    if (stopReason != "end_turn")
    {
      throw new InvalidOperationException(
          $"Anthropic response incomplete: {stopReason}");
    }

    var parts = root.GetProperty("content")
        .EnumerateArray()
        .Where(item =>
            item.GetProperty("type").GetString() == "text")
        .Select(item =>
            item.GetProperty("text").GetString() ?? "");

    string result = string.Concat(parts);

    if (string.IsNullOrWhiteSpace(result))
      throw new InvalidOperationException(
          "Anthropic returned an empty response.");

    return result;
  }
}
