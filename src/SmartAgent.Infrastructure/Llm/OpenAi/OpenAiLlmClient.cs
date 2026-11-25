using System.Text.Json;
using OpenAI.Chat;
using SmartAgent.Core.Agent;
using SmartAgent.Core.Interfaces;
using SmartAgent.Infrastructure.Llm.Shared;

namespace SmartAgent.Infrastructure.Llm.OpenAi;

public sealed class OpenAiLlmClient : ILlmClient
{
  private readonly ChatClient _client;
  private readonly string _model;

  public OpenAiLlmClient(string model, string apiKey)
  {
    ArgumentException.ThrowIfNullOrWhiteSpace(model);
    ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);

    _model = model;
    _client = new ChatClient(model, apiKey);
  }

  public async Task<AgentDecision> GetNextActionAsync(
      AgentRequest request,
      CancellationToken cancellationToken = default)
  {
    string contextJson = AgentProtocol.BuildContext(request);

    List<ChatMessage> messages =
    [
        new SystemChatMessage(AgentProtocol.SystemPrompt),
        new UserChatMessage(contextJson)
    ];

    var options = new ChatCompletionOptions
    {
      ResponseFormat =
            ChatResponseFormat.CreateJsonSchemaFormat(
                jsonSchemaFormatName: "smartagent_action",
                jsonSchema: BinaryData.FromString(
                    AgentProtocol.Schema),
                jsonSchemaIsStrict: true)
    };

    //delete
    string? traceId = null;
    if (LlmTraceWriter.Enabled)
    {
      traceId =
          $"{DateTime.UtcNow:yyyyMMdd_HHmmss_fff}_" +
          Guid.NewGuid().ToString("N");

      await LlmTraceWriter.WriteAsync(
          traceId,
          "request",
          new
          {
            model = _model,

            messages = new[]
              {
                new
                {
                    role = "system",
                    content = AgentProtocol.SystemPrompt
                },
                new
                {
                    role = "user",
                    content = contextJson
                }
              },

            parsedContext =
                  JsonSerializer.Deserialize<JsonElement>(contextJson),

            responseSchema =
                  JsonSerializer.Deserialize<JsonElement>(AgentProtocol.Schema),

          },
          cancellationToken);
    }

    var response = await _client.CompleteChatAsync(
        messages,
        options,
        cancellationToken);

    var completion = response.Value;

    if (completion.FinishReason != ChatFinishReason.Stop)
    {
      throw new InvalidOperationException(
          $"LLM response was not completed: {completion.FinishReason}");
    }

    string text = string.Concat(
        completion.Content.Select(part => part.Text));

    //DELETE
    if (traceId is not null)
    {
      var usage = completion.Usage;
      await LlmTraceWriter.WriteAsync(
          traceId,
          "parsed",
          new
          {
            text,
            usage = usage is null ? null : new
            {
              inputTokens = usage.InputTokenCount,
              outputTokens = usage.OutputTokenCount,
              totalTokens = usage.TotalTokenCount,
              cachedInputTokens =
                    usage.InputTokenDetails?.CachedTokenCount,
              reasoningTokens =
                    usage.OutputTokenDetails?.ReasoningTokenCount
            }
          },
          cancellationToken);
    }

    return AgentProtocol.ParseDecision(text);
  }
}
