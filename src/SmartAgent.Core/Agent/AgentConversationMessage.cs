namespace SmartAgent.Core.Agent;

public sealed record AgentConversationMessage(
    string Role,
    string Text
);
