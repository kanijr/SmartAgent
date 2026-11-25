namespace SmartAgent.Core.Agent;

public sealed record AgentWriteEntry(
    string Kind,
    string Path,
    string Content,
    bool Overwrite
);
