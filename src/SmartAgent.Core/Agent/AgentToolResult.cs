
namespace SmartAgent.Core.Agent;

public sealed record AgentToolResult(
    bool Succeeded,
    string Output,
    string Error,
    TimeSpan Duration,
    bool Truncated = false
);
