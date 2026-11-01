
using SmartAgent.Core.Execution;

namespace SmartAgent.Core.Agent;

public sealed record AgentStep(
    string Command,
    CommandExecutionResult Result
);
