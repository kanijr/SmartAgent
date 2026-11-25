
using SmartAgent.Core.Agent;
using SmartAgent.Core.Interfaces;
using SmartAgent.Core.Security;
using SmartAgent.Infrastructure.Llm.Shared;

namespace SmartAgent.Infrastructure.Llm.Anthropic;

public sealed class AnthropicRiskAnalyzer : IAgentRiskAnalyzer
{
  private readonly string _model;
  private readonly string _apiKey;

  public AnthropicRiskAnalyzer(string model, string apiKey)
  {
    ArgumentException.ThrowIfNullOrWhiteSpace(model);
    ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);

    _model = model;
    _apiKey = apiKey;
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

    string response = await AnthropicMessages.SendAsync(
        model: _model,
        apiKey: _apiKey,
        systemPrompt: RiskProtocol.SystemPrompt,
        contextJson: contextJson,
        schema: RiskProtocol.Schema,
        maxTokens: 2048,
        cancellationToken: cancellationToken);

    return RiskProtocol.ParseAssessment(response);
  }
}
