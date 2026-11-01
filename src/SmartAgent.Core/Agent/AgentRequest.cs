
namespace SmartAgent.Core.Agent;

public sealed record AgentRequest(
    string UserTask,
    SystemContext System,
    IReadOnlyList<AgentStep> History
);
