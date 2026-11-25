using SmartAgent.Core.History;

namespace SmartAgent.Core.Interfaces;

public interface IAgentSessionService
{
  Task<IReadOnlyList<AgentSessionSummary>> GetSessionsAsync(
      CancellationToken cancellationToken = default);

  Task<IReadOnlyList<AgentHistoryEvent>> GetEventsAsync(
      Guid sessionId,
      CancellationToken cancellationToken = default);

  Task<IReadOnlyList<AgentHistoryRun>> GetRunsAsync(
      Guid sessionId,
      CancellationToken cancellationToken = default);

  Task DeleteSessionAsync(
      Guid sessionId,
      CancellationToken cancellationToken = default);
}
