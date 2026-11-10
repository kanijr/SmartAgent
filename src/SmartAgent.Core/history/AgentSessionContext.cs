using SmartAgent.Core.Agent;

namespace SmartAgent.Core.History;

public sealed record AgentSessionContext(
    Guid SessionId,
    string OriginalTask,
    SystemContext System,
    IReadOnlyList<AgentConversationMessage> Conversation,
    IReadOnlyList<AgentStep> RecentSteps,
    string LastRunStatus
);
