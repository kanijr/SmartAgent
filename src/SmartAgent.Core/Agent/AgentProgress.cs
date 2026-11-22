
using SmartAgent.Core.Security;

namespace SmartAgent.Core.Agent;

public enum AgentProgressKind
{
  Planning,
  RiskAnalysis,
  ActionProposed,
  CommandCompleted,
  RiskAssessed
}

public sealed record AgentProgress(
    AgentProgressKind Kind,
    int StepNumber,
    string Message,
    AgentDecision? Decision = null,
    AgentStep? Step = null,
    RiskAssessment? Assessment = null
);
