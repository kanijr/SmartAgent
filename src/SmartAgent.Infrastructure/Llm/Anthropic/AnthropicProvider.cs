
using SmartAgent.Core.Interfaces;
using SmartAgent.Core.Llm;

namespace SmartAgent.Infrastructure.Llm.Anthropic;

public sealed class AnthropicProvider : ILlmProvider
{
  public string Id => "anthropic";
  public string DisplayName => "Anthropic";
  private const string Fable = "claude-fable-5-2";
  private const string Opus = "claude-opus-5-5";
  private const string Sonnet = "claude-sonnet-5-5";
  private const string Haiku = "claude-haiku-5-5";

  public IReadOnlyList<ModelInfo> Models { get; } =
  [
      new(Fable, "Claude Fable 5.2", RiskModelId: Sonnet),
      new(Opus, "Claude Opus 5.5", RiskModelId: Sonnet),
      new(Sonnet, "Claude Sonnet 5.5", RiskModelId: Haiku),
  ];

  public ILlmClient CreateClient(ModelInfo model, string apiKey) =>
      new AnthropicLlmClient(model.Id, apiKey);

  public IAgentRiskAnalyzer CreateRiskAnalyzer(
      ModelInfo model,
      string apiKey) =>
      new AnthropicRiskAnalyzer(model.RiskModelId, apiKey);
}
