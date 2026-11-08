
namespace SmartAgent.Core.Agent;

public enum AgentRunStatus
{
  Completed,
  NeedsUserInput,
  Rejected,
  Blocked,
  StepLimitReached
}

public sealed record AgentRunResult(
    AgentRunStatus Status,
    string Message,
    IReadOnlyList<AgentStep> History,
    Guid? SessionId = null
);
