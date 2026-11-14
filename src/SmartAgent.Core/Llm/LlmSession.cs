using SmartAgent.Core.Interfaces;

namespace SmartAgent.Core.Llm;

public sealed record LlmSession(
    ILlmClient Llm,
    IAgentRiskAnalyzer RiskAnalyzer,
    LlmSettings Profile
);