
namespace SmartAgent.Core.Agent;

public sealed record AgentStep(
    AgentActionType Type,
    string Action,
    string StandardOutput,
    string StandardError,
    bool Succeeded,
    int? ExitCode,
    TimeSpan Duration,
    bool TimedOut = false,
    bool OutputTruncated = false,
    bool ErrorTruncated = false,
    string? WriteHandoff = null,
    IReadOnlyList<AgentWriteEntry>? WrittenEntries = null
);
