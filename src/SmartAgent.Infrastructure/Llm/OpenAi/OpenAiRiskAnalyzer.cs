
using System.Text.Json;
using OpenAI.Chat;
using SmartAgent.Core.Agent;
using SmartAgent.Core.Interfaces;
using SmartAgent.Core.Security;
using SmartAgent.Infrastructure.Llm.Shared;

namespace SmartAgent.Infrastructure.Llm.OpenAi;

public sealed class OpenAiRiskAnalyzer : IAgentRiskAnalyzer
{
  private readonly ChatClient _client;
  private readonly string _model;

  public OpenAiRiskAnalyzer(string model, string apiKey)
  {
    ArgumentException.ThrowIfNullOrWhiteSpace(model);
    ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);

    _model = model;
    _client = new ChatClient(model, apiKey);
  }


  public async Task<RiskAssessment> AnalyzeAsync(
      AgentRequest request,
      AgentDecision decision,
      CommandReview policyReview,
      CancellationToken cancellationToken = default)
  {
    string contextJson = RiskProtocol.BuildContext(
        request,
        decision,
        policyReview);

    List<ChatMessage> messages =
    [
        new SystemChatMessage(RiskProtocol.SystemPrompt),
        new UserChatMessage(contextJson)
    ];

    var options = new ChatCompletionOptions
    {
      ResponseFormat =
            ChatResponseFormat.CreateJsonSchemaFormat(
                jsonSchemaFormatName: "agent_risk_review",
                jsonSchema: BinaryData.FromString(
                    RiskProtocol.Schema),
                jsonSchemaIsStrict: true)
    };

    var response = await _client.CompleteChatAsync(
        messages,
        options,
        cancellationToken);

    var completion = response.Value;

    if (completion.FinishReason != ChatFinishReason.Stop)
    {
      throw new InvalidOperationException(
          "Risk analysis was not completed.");
    }

    string text = string.Concat(
        completion.Content.Select(part => part.Text));

    return RiskProtocol.ParseAssessment(text);
  }
}
