namespace SmartAgent.Core.History;

public sealed record AgentHistoryRun(
    Guid RunId,
    Guid SessionId,
    string UserTask,
    string Status,
    string? Summary,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? FinishedAtUtc
);