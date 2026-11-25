using SmartAgent.Core.Interfaces;
using SmartAgent.Core.Llm;

namespace SmartAgent.Infrastructure.Llm.OpenAi;

public sealed class OpenAiProvider : ILlmProvider
{
  public string Id => "openai";
  public string DisplayName => "OpenAI";

  private const string Astra = "gpt-6-astra";
  private const string Sol = "gpt-6.1-sol";
  private const string Terra = "gpt-6.1-terra";
  private const string Luna = "gpt-6-luna";

  public IReadOnlyList<ModelInfo> Models { get; } =
  [
      new(Astra, "GPT-6 Astra",   RiskModelId: Terra),
      new(Sol,   "GPT-6.1 Sol",   RiskModelId: Luna),
      new(Terra, "GPT-6.1 Terra", RiskModelId: Luna)
  ];

  public ILlmClient CreateClient(ModelInfo model, string apiKey) =>
      new OpenAiLlmClient(model.Id, apiKey);

  public IAgentRiskAnalyzer CreateRiskAnalyzer(ModelInfo model, string apiKey) =>
      new OpenAiRiskAnalyzer(model.RiskModelId, apiKey);
}