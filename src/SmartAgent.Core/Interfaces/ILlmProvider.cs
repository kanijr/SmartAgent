using SmartAgent.Core.Llm;

namespace SmartAgent.Core.Interfaces;

public interface ILlmProvider
{
  string Id { get; }
  string DisplayName { get; }
  IReadOnlyList<ModelInfo> Models { get; }
  ILlmClient CreateClient(ModelInfo model, string apikey);
  IAgentRiskAnalyzer CreateRiskAnalyzer(ModelInfo model, string apikey);
}