
namespace SmartAgent.Core.Agent;

public sealed record AgentRequest(
    string UserTask,
    SystemContext System,
    IReadOnlyList<AgentStep> History,
    Guid? SessionId = null,
    string? OriginalTask = null,
    IReadOnlyList<AgentConversationMessage>? Conversation = null,
    int CurrentRunSteps = 0,
    string TaskState = ""
);
