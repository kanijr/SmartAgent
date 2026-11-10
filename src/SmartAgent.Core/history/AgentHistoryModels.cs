
namespace SmartAgent.Core.History;

public sealed record AgentHistoryRunIds(
    Guid SessionId,
    Guid RunId
);

public sealed record AgentSessionSummary(
    Guid Id,
    string Title,
    DateTimeOffset UpdatedAtUtc,
    string LastStatus,
    string WorkingDirectory
);

public sealed record AgentHistoryEvent(
    long Id,
    Guid RunId,
    string Kind,
    int StepNumber,
    string PayloadJson,
    DateTimeOffset CreatedAtUtc
);
