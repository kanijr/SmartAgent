
namespace SmartAgent.Core.Agent;

public enum AgentRunStatus
{
  Completed,
  NeedsUserInput,
  Rejected,
  StepLimitReached
}

public sealed record AgentRunResult(
    AgentRunStatus Status,
    string Message,
    IReadOnlyList<AgentStep> History
);
