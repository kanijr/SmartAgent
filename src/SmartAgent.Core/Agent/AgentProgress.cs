
namespace SmartAgent.Core.Agent;

public enum AgentProgressKind
{
  Planning,
  ActionProposed,
  CommandCompleted
}

public sealed record AgentProgress(
    AgentProgressKind Kind,
    int StepNumber,
    string Message,
    AgentDecision? Decision = null,
    AgentStep? Step = null
);
